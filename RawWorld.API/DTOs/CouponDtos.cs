namespace RawWorld.API.DTOs;

public record CouponDto(int Id, string Code, decimal DiscountPercent, decimal MinOrderAmount,
                        DateTime? ExpiresAt, bool IsActive, int? MaxRedemptions, int TimesRedeemed);

public record CreateCouponDto(string Code, decimal DiscountPercent, decimal MinOrderAmount,
                              DateTime? ExpiresAt, int? MaxRedemptions);

public record ValidateCouponDto(string Code, decimal Subtotal);

public record CouponValidationDto(bool IsValid, string? Error, decimal DiscountAmount, decimal FinalTotal);
