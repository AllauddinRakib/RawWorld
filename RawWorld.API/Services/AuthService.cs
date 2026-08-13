namespace RawWorld.API.Services;

using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using BCrypt.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
using RawWorld.API.Models;

public enum RegisterOutcome { Success, EmailTaken }

public interface IAuthService
{
    Task<(RegisterOutcome Outcome, AuthResponseDto? Tokens)> RegisterAsync(RegisterDto dto);
    Task<AuthResponseDto?> LoginAsync(LoginDto dto);
    Task<AuthResponseDto?> RefreshAsync(string token);
    Task LogoutAsync(string refreshToken);
    Task<bool> ChangePasswordAsync(int userId, string currentPassword, string newPassword);
}

public class AuthService(AppDbContext db, IConfiguration cfg, ILogger<AuthService> logger) : IAuthService
{
    private const int MaxFailedAttempts = 5;
    private static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan RefreshTokenLifetime = TimeSpan.FromDays(7);

    /// <summary>
    /// A real BCrypt hash used only to burn the same CPU time as a genuine verify when
    /// the email does not exist. Without it, "no such user" returns in about a
    /// millisecond while a real account costs ~100ms, which reveals which addresses
    /// are registered.
    /// </summary>
    private static readonly string DummyHash = BCrypt.HashPassword("not-a-real-password");

    public async Task<(RegisterOutcome, AuthResponseDto?)> RegisterAsync(RegisterDto dto)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email))
            return (RegisterOutcome.EmailTaken, null);

        var user = new User
        {
            FullName = dto.FullName.Trim(),
            Email = email,
            PasswordHash = BCrypt.HashPassword(dto.Password)
        };
        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two concurrent registrations raced past the AnyAsync check above;
            // the unique index on Email is the real guard, this just makes the loser fail cleanly.
            return (RegisterOutcome.EmailTaken, null);
        }
        return (RegisterOutcome.Success, await IssueTokensAsync(user, Guid.NewGuid()));
    }

    public async Task<AuthResponseDto?> LoginAsync(LoginDto dto)
    {
        var email = dto.Email.Trim().ToLowerInvariant();
        var now = DateTime.UtcNow;
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email);

        if (user == null)
        {
            BCrypt.Verify(dto.Password, DummyHash);
            return null;
        }

        // A locked account is refused without checking the password at all, so the
        // lockout cannot be worn down by continuing to guess.
        if (user.IsLockedOut(now))
        {
            logger.LogWarning("Rejected a login for locked-out user {UserId}.", user.Id);
            return null;
        }

        if (!BCrypt.Verify(dto.Password, user.PasswordHash))
        {
            user.FailedLoginAttempts++;
            if (user.FailedLoginAttempts >= MaxFailedAttempts)
            {
                user.LockoutEndsAt = now.Add(LockoutDuration);
                user.FailedLoginAttempts = 0;
                logger.LogWarning("Locked user {UserId} out until {Until} after repeated failures.",
                    user.Id, user.LockoutEndsAt);
            }
            await db.SaveChangesAsync();
            return null;
        }

        if (user.FailedLoginAttempts != 0 || user.LockoutEndsAt != null)
        {
            user.FailedLoginAttempts = 0;
            user.LockoutEndsAt = null;
            await db.SaveChangesAsync();
        }

        return await IssueTokensAsync(user, Guid.NewGuid());
    }

    public async Task<AuthResponseDto?> RefreshAsync(string token)
    {
        var hash = HashToken(token);

        // Read without tracking. Revocation below is done with ExecuteUpdate, which
        // writes straight to the database and leaves any tracked copy stale -- a
        // tracked read could then hand back a token this same context has already
        // revoked.
        var stored = await db.RefreshTokens
            .AsNoTracking()
            .Where(r => r.TokenHash == hash)
            .Select(r => new { r.Id, r.UserId, r.FamilyId, r.IsRevoked, r.ExpiresAt })
            .FirstOrDefaultAsync();

        if (stored == null) return null;

        // The token is real but was already exchanged. Either it leaked and someone
        // else is replaying it, or the legitimate client's copy leaked and was used.
        // Both cases are answered the same way: kill every token in the chain and
        // force a fresh sign-in.
        if (stored.IsRevoked)
        {
            var revoked = await db.RefreshTokens
                .Where(r => r.FamilyId == stored.FamilyId && !r.IsRevoked)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsRevoked, true));
            logger.LogWarning(
                "Refresh token reuse detected for user {UserId}; revoked {Count} token(s) in family {Family}.",
                stored.UserId, revoked, stored.FamilyId);
            return null;
        }

        if (stored.ExpiresAt <= DateTime.UtcNow) return null;

        // Consume the token as a conditional update, so two requests racing with the
        // same refresh token cannot both be issued a new pair.
        var consumed = await db.RefreshTokens
            .Where(r => r.Id == stored.Id && !r.IsRevoked)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsRevoked, true));
        if (consumed == 0) return null;

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == stored.UserId);
        if (user == null) return null;

        return await IssueTokensAsync(user, stored.FamilyId);
    }

    public async Task LogoutAsync(string refreshToken)
    {
        var hash = HashToken(refreshToken);
        var stored = await db.RefreshTokens.AsNoTracking()
            .Where(r => r.TokenHash == hash)
            .Select(r => new { r.FamilyId })
            .FirstOrDefaultAsync();
        if (stored == null) return;

        // Revoking the family (not just this token) means a stolen earlier token in
        // the same chain cannot be used to resume the session after a sign-out.
        await db.RefreshTokens
            .Where(r => r.FamilyId == stored.FamilyId && !r.IsRevoked)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsRevoked, true));
    }

    public async Task<bool> ChangePasswordAsync(int userId, string currentPassword, string newPassword)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null || !BCrypt.Verify(currentPassword, user.PasswordHash)) return false;

        user.PasswordHash = BCrypt.HashPassword(newPassword);
        user.FailedLoginAttempts = 0;
        user.LockoutEndsAt = null;
        await db.SaveChangesAsync();

        // Changing a password ends every other session's ability to renew.
        await db.RefreshTokens
            .Where(r => r.UserId == userId && !r.IsRevoked)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsRevoked, true));
        return true;
    }

    /// <param name="familyId">
    /// Carried across rotations so a whole chain can be revoked at once; a fresh
    /// sign-in starts a new family.
    /// </param>
    private async Task<AuthResponseDto> IssueTokensAsync(User user, Guid familyId)
    {
        var access = GenerateJwt(user);
        var refresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = HashToken(refresh),
            FamilyId = familyId,
            ExpiresAt = DateTime.UtcNow.Add(RefreshTokenLifetime)
        });
        await db.SaveChangesAsync();

        // Opportunistic cleanup so the table does not grow without bound.
        await db.RefreshTokens
            .Where(r => r.UserId == user.Id && r.ExpiresAt < DateTime.UtcNow.AddDays(-30))
            .ExecuteDeleteAsync();

        return new AuthResponseDto(access, refresh, user.Role);
    }

    internal static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private string GenerateJwt(User user)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(cfg["Jwt:Key"]!));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Email,          user.Email),
            new Claim(ClaimTypes.Role,           user.Role),
            new Claim(ClaimTypes.Name,           user.FullName),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };
        var token = new JwtSecurityToken(
            issuer: cfg["Jwt:Issuer"],
            audience: cfg["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(int.Parse(cfg["Jwt:ExpiryMinutes"]!)),
            signingCredentials: creds
        );
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
