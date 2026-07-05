namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
using RawWorld.API.Models;

public interface ICouponService
{
    Task<CouponValidationDto> ValidateAsync(string code, decimal subtotal);
    Task<Coupon?> FindRedeemableAsync(string code, decimal subtotal);
    Task<List<CouponDto>> GetAllAsync();
    Task<CouponDto> CreateAsync(CreateCouponDto dto);
    Task<bool> DeleteAsync(int id);
}

public class CouponService(AppDbContext db) : ICouponService
{
    public async Task<CouponValidationDto> ValidateAsync(string code, decimal subtotal)
    {
        var (coupon, error) = await LookupAsync(code, subtotal);
        if (coupon == null) return new CouponValidationDto(false, error, 0, subtotal);

        var discount = Math.Round(subtotal * coupon.DiscountPercent / 100m, 2);
        return new CouponValidationDto(true, null, discount, subtotal - discount);
    }

    public async Task<Coupon?> FindRedeemableAsync(string code, decimal subtotal)
    {
        var (coupon, _) = await LookupAsync(code, subtotal);
        return coupon;
    }

    private async Task<(Coupon? coupon, string? error)> LookupAsync(string code, decimal subtotal)
    {
        var coupon = await db.Coupons.FirstOrDefaultAsync(c => c.Code.ToUpper() == code.ToUpper());
        if (coupon == null) return (null, "Invalid coupon code");
        if (!coupon.IsActive) return (null, "This coupon is no longer active");
        if (coupon.ExpiresAt.HasValue && coupon.ExpiresAt < DateTime.UtcNow) return (null, "This coupon has expired");
        if (coupon.MaxRedemptions.HasValue && coupon.TimesRedeemed >= coupon.MaxRedemptions)
            return (null, "This coupon has reached its redemption limit");
        if (subtotal < coupon.MinOrderAmount)
            return (null, $"Minimum order amount for this coupon is £{coupon.MinOrderAmount:F2}");
        return (coupon, null);
    }

    public async Task<List<CouponDto>> GetAllAsync() =>
        await db.Coupons.Select(c => ToDto(c)).ToListAsync();

    public async Task<CouponDto> CreateAsync(CreateCouponDto dto)
    {
        var coupon = new Coupon
        {
            Code = dto.Code.ToUpper(),
            DiscountPercent = dto.DiscountPercent,
            MinOrderAmount = dto.MinOrderAmount,
            ExpiresAt = dto.ExpiresAt,
            MaxRedemptions = dto.MaxRedemptions
        };
        db.Coupons.Add(coupon);
        await db.SaveChangesAsync();
        return ToDto(coupon);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var c = await db.Coupons.FindAsync(id);
        if (c == null) return false;
        db.Coupons.Remove(c);
        await db.SaveChangesAsync();
        return true;
    }

    private static CouponDto ToDto(Coupon c) => new(c.Id, c.Code, c.DiscountPercent, c.MinOrderAmount,
        c.ExpiresAt, c.IsActive, c.MaxRedemptions, c.TimesRedeemed);
}
