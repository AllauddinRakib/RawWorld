namespace RawWorld.API.Models;

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = "Customer";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Profile
    public string? PhoneNumber { get; set; }

    // Lockout. Repeated failures on one account are throttled independently of the
    // per-IP rate limit, so an attacker spreading attempts across many addresses
    // still cannot grind a single account's password.
    public int FailedLoginAttempts { get; set; }
    public DateTime? LockoutEndsAt { get; set; }

    public bool IsLockedOut(DateTime utcNow) => LockoutEndsAt.HasValue && LockoutEndsAt > utcNow;
}

public class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }

    /// <summary>
    /// SHA-256 of the token that was handed to the client -- never the token itself.
    /// Read access to this table therefore does not yield usable credentials.
    /// (The value is 256 bits of CSPRNG output, so a plain hash is enough; there is
    /// no low-entropy guess space for a password-style KDF to defend against.)
    /// </summary>
    public string TokenHash { get; set; } = "";

    /// <summary>
    /// Identifies one chain of rotated tokens. If a token that has already been
    /// exchanged is presented again, the whole family is revoked: either it leaked,
    /// or the legitimate holder's copy did.
    /// </summary>
    public Guid FamilyId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public bool IsRevoked { get; set; }
    public User? User { get; set; }
}
