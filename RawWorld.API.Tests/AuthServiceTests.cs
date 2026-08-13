namespace RawWorld.API.Tests;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
using RawWorld.API.Services;

public class AuthServiceTests
{
    private static AuthService Build(AppDbContext db)
    {
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "test-signing-key-that-is-at-least-32-bytes-long",
            ["Jwt:Issuer"] = "RawWorld.Tests",
            ["Jwt:Audience"] = "RawWorld.Tests",
            ["Jwt:ExpiryMinutes"] = "60"
        }).Build();

        return new AuthService(db, cfg, NullLogger<AuthService>.Instance);
    }

    private static RegisterDto NewUser(string email = "shopper@example.com") =>
        new("Test Shopper", email, "CorrectHorse1!");

    [Fact]
    public async Task RegisterAsync_SecondTimeWithSameEmail_IsRefused()
    {
        using var db = new SqliteTestDb();
        var svc = Build(db.Context);

        var (first, tokens) = await svc.RegisterAsync(NewUser());
        var (second, _) = await svc.RegisterAsync(NewUser());

        Assert.Equal(RegisterOutcome.Success, first);
        Assert.NotNull(tokens);
        Assert.Equal(RegisterOutcome.EmailTaken, second);
    }

    [Fact]
    public async Task RefreshTokensAreNeverStoredInPlaintext()
    {
        using var db = new SqliteTestDb();
        var svc = Build(db.Context);
        var (_, tokens) = await svc.RegisterAsync(NewUser());

        var stored = await db.NewContext().RefreshTokens.SingleAsync();

        Assert.NotEqual(tokens!.RefreshToken, stored.TokenHash);
        Assert.Equal(AuthService.HashToken(tokens.RefreshToken), stored.TokenHash);
    }

    [Fact]
    public async Task LoginAsync_WithWrongPassword_ReturnsNull()
    {
        using var db = new SqliteTestDb();
        var svc = Build(db.Context);
        await svc.RegisterAsync(NewUser());

        Assert.Null(await svc.LoginAsync(new LoginDto("shopper@example.com", "wrong")));
    }

    [Fact]
    public async Task LoginAsync_WithUnknownEmail_ReturnsNull()
    {
        using var db = new SqliteTestDb();
        var svc = Build(db.Context);

        Assert.Null(await svc.LoginAsync(new LoginDto("nobody@example.com", "whatever")));
    }

    [Fact]
    public async Task LoginAsync_LocksTheAccountAfterRepeatedFailures()
    {
        using var db = new SqliteTestDb();
        var svc = Build(db.Context);
        await svc.RegisterAsync(NewUser());

        for (var i = 0; i < 5; i++)
            await svc.LoginAsync(new LoginDto("shopper@example.com", "wrong"));

        // The correct password is now refused too: the lockout is checked before the
        // password, so guessing cannot be continued past the threshold.
        Assert.Null(await svc.LoginAsync(new LoginDto("shopper@example.com", "CorrectHorse1!")));

        var user = await db.NewContext().Users.SingleAsync();
        Assert.NotNull(user.LockoutEndsAt);
        Assert.True(user.IsLockedOut(DateTime.UtcNow));
    }

    [Fact]
    public async Task LoginAsync_SuccessfulSignIn_ClearsTheFailureCounter()
    {
        using var db = new SqliteTestDb();
        var svc = Build(db.Context);
        await svc.RegisterAsync(NewUser());

        await svc.LoginAsync(new LoginDto("shopper@example.com", "wrong"));
        await svc.LoginAsync(new LoginDto("shopper@example.com", "wrong"));
        Assert.NotNull(await svc.LoginAsync(new LoginDto("shopper@example.com", "CorrectHorse1!")));

        Assert.Equal(0, (await db.NewContext().Users.SingleAsync()).FailedLoginAttempts);
    }

    [Fact]
    public async Task RefreshAsync_RotatesTheToken()
    {
        using var db = new SqliteTestDb();
        var svc = Build(db.Context);
        var (_, initial) = await svc.RegisterAsync(NewUser());

        var refreshed = await svc.RefreshAsync(initial!.RefreshToken);

        Assert.NotNull(refreshed);
        Assert.NotEqual(initial.RefreshToken, refreshed!.RefreshToken);

        var oldRow = await db.NewContext().RefreshTokens
            .SingleAsync(r => r.TokenHash == AuthService.HashToken(initial.RefreshToken));
        Assert.True(oldRow.IsRevoked);
    }

    [Fact]
    public async Task RefreshAsync_ReusingAConsumedToken_RevokesTheWholeFamily()
    {
        // If a rotated token turns up again, either it leaked or the client's copy did.
        // Both are answered by invalidating every token in the chain, which forces a
        // fresh sign-in and cuts off whoever is holding the stolen copy.
        using var db = new SqliteTestDb();
        var svc = Build(db.Context);
        var (_, initial) = await svc.RegisterAsync(NewUser());

        var second = await svc.RefreshAsync(initial!.RefreshToken);
        Assert.NotNull(second);

        // The attacker replays the already-exchanged token.
        Assert.Null(await svc.RefreshAsync(initial.RefreshToken));

        // ...which also kills the legitimate client's current token.
        Assert.Null(await svc.RefreshAsync(second!.RefreshToken));

        Assert.All(await db.NewContext().RefreshTokens.ToListAsync(), r => Assert.True(r.IsRevoked));
    }

    [Fact]
    public async Task RefreshAsync_WithAnUnknownToken_ReturnsNull()
    {
        using var db = new SqliteTestDb();
        var svc = Build(db.Context);

        Assert.Null(await svc.RefreshAsync("not-a-real-token"));
    }

    [Fact]
    public async Task LogoutAsync_PreventsFurtherRefreshes()
    {
        using var db = new SqliteTestDb();
        var svc = Build(db.Context);
        var (_, tokens) = await svc.RegisterAsync(NewUser());

        await svc.LogoutAsync(tokens!.RefreshToken);

        Assert.Null(await svc.RefreshAsync(tokens.RefreshToken));
    }

    [Fact]
    public async Task ChangePasswordAsync_RequiresTheCurrentPassword()
    {
        using var db = new SqliteTestDb();
        var svc = Build(db.Context);
        await svc.RegisterAsync(NewUser());
        var userId = (await db.NewContext().Users.SingleAsync()).Id;

        Assert.False(await svc.ChangePasswordAsync(userId, "wrong", "NewPassword1!"));
        Assert.NotNull(await svc.LoginAsync(new LoginDto("shopper@example.com", "CorrectHorse1!")));
    }

    [Fact]
    public async Task ChangePasswordAsync_RevokesEveryOutstandingRefreshToken()
    {
        using var db = new SqliteTestDb();
        var svc = Build(db.Context);
        var (_, tokens) = await svc.RegisterAsync(NewUser());
        var userId = (await db.NewContext().Users.SingleAsync()).Id;

        Assert.True(await svc.ChangePasswordAsync(userId, "CorrectHorse1!", "NewPassword1!"));

        Assert.Null(await svc.RefreshAsync(tokens!.RefreshToken));
        Assert.NotNull(await svc.LoginAsync(new LoginDto("shopper@example.com", "NewPassword1!")));
    }
}
