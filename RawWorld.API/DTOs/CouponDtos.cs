namespace RawWorld.API.DTOs;

using System.ComponentModel.DataAnnotations;

public record CouponDto(int Id, string Code, decimal DiscountPercent, decimal MinOrderAmount,
                        DateTime? ExpiresAt, bool IsActive, int? MaxRedemptions, int TimesRedeemed);

public record CreateCouponDto(
    [Required, StringLength(40, MinimumLength = 3), RegularExpression("^[A-Za-z0-9_-]+$")] string Code,
    [Range(1, 100)] decimal DiscountPercent,
    [Range(0, 100000)] decimal MinOrderAmount,
    DateTime? ExpiresAt,
    [Range(1, int.MaxValue)] int? MaxRedemptions);

public record ValidateCouponDto(
    [Required, StringLength(40)] string Code,
    [Range(0, 1_000_000)] decimal Subtotal);

public record CouponValidationDto(bool IsValid, string? Error, decimal DiscountAmount, decimal FinalTotal);
