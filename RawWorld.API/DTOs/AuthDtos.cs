namespace RawWorld.API.DTOs;

using System.ComponentModel.DataAnnotations;

public record RegisterDto(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, StringLength(255)] string Email,
    [Required, StringLength(100, MinimumLength = 8)] string Password);

public record LoginDto(
    [Required, EmailAddress, StringLength(255)] string Email,
    [Required] string Password);

public record AuthResponseDto(string AccessToken, string RefreshToken, string Role);

public record RefreshDto([Required] string RefreshToken);
