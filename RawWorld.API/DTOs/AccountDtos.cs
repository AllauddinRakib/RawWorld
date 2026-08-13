namespace RawWorld.API.DTOs;

using System.ComponentModel.DataAnnotations;

public record ChangePasswordDto(
    [Required] string CurrentPassword,
    [Required, StringLength(100, MinimumLength = 8)] string NewPassword);

public record AddressDto(int Id, string Label, string RecipientName, string Line1, string? Line2,
                         string City, string Postcode, string Country, string? PhoneNumber,
                         bool IsDefault, string SingleLine);

public record SaveAddressDto(
    [Required, StringLength(40, MinimumLength = 1)] string Label,
    [Required, StringLength(100, MinimumLength = 2)] string RecipientName,
    [Required, StringLength(200, MinimumLength = 2)] string Line1,
    [StringLength(200)] string? Line2,
    [Required, StringLength(80, MinimumLength = 1)] string City,
    [Required, StringLength(20, MinimumLength = 2)] string Postcode,
    [Required, StringLength(60, MinimumLength = 2)] string Country,
    [StringLength(30), Phone] string? PhoneNumber,
    bool IsDefault);

public record ProfileDto(int Id, string FullName, string Email, string? PhoneNumber,
                         string Role, DateTime MemberSince, int OrderCount, decimal TotalSpent);

public record UpdateProfileDto(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [StringLength(30), Phone] string? PhoneNumber);

public record NotificationDto(int Id, string Title, string Body, string Type,
                              int? OrderId, bool IsRead, DateTime CreatedAt);
