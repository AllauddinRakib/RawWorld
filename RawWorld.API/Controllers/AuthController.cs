namespace RawWorld.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RawWorld.API.DTOs;
using RawWorld.API.Services;

[ApiController, Route("api/auth"), EnableRateLimiting("auth")]
public class AuthController(IAuthService svc) : ApiControllerBase
{
    [AllowAnonymous]
    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterDto dto)
    {
        var (outcome, tokens) = await svc.RegisterAsync(dto);

        // This response does tell an attacker whether an address is registered. The
        // alternative -- accepting every registration and confirming out of band --
        // needs email delivery, which this service does not have yet. The 10/min
        // limit on this route is what currently bounds enumeration.
        return outcome == RegisterOutcome.EmailTaken
            ? Conflict("That email address is already registered.")
            : Ok(tokens);
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginDto dto)
    {
        var res = await svc.LoginAsync(dto);
        // Deliberately identical for unknown email, wrong password and locked-out
        // account, so none of those states can be told apart from the outside.
        return res == null ? Unauthorized("Invalid credentials") : Ok(res);
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(RefreshDto dto)
    {
        var res = await svc.RefreshAsync(dto.RefreshToken);
        return res == null ? Unauthorized("Invalid or expired token") : Ok(res);
    }

    /// <summary>
    /// Revokes the refresh-token chain behind this session. The access token stays
    /// valid until it expires (at most Jwt:ExpiryMinutes) -- clients drop it on sign-out.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(RefreshDto dto)
    {
        await svc.LogoutAsync(dto.RefreshToken);
        return NoContent();
    }

    [Authorize]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordDto dto)
    {
        var ok = await svc.ChangePasswordAsync(UserId, dto.CurrentPassword, dto.NewPassword);
        return ok ? NoContent() : BadRequest("Your current password is incorrect.");
    }
}
