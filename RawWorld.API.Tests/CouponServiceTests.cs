namespace RawWorld.API.Tests;

using RawWorld.API.Models;
using RawWorld.API.Services;

public class CouponServiceTests
{
    [Fact]
    public async Task ValidateAsync_UnknownCode_ReturnsInvalid()
    {
        using var db = new SqliteTestDb();
        var svc = new CouponService(db.Context);

        var result = await svc.ValidateAsync("NOPE", 100m);

        Assert.False(result.IsValid);
        Assert.Equal("Invalid coupon code", result.Error);
    }

    [Fact]
    public async Task ValidateAsync_BelowMinimumOrder_ReturnsInvalid()
    {
        using var db = new SqliteTestDb();
        db.Context.Coupons.Add(new Coupon { Code = "BIGSPEND", DiscountPercent = 20, MinOrderAmount = 50, IsActive = true });
        await db.Context.SaveChangesAsync();
        var svc = new CouponService(db.Context);

        var result = await svc.ValidateAsync("BIGSPEND", 10m);

        Assert.False(result.IsValid);
        Assert.Contains("Minimum order amount", result.Error);
    }

    [Fact]
    public async Task ValidateAsync_Expired_ReturnsInvalid()
    {
        using var db = new SqliteTestDb();
        db.Context.Coupons.Add(new Coupon
        {
            Code = "OLD",
            DiscountPercent = 10,
            MinOrderAmount = 0,
            IsActive = true,
            ExpiresAt = DateTime.UtcNow.AddDays(-1)
        });
        await db.Context.SaveChangesAsync();
        var svc = new CouponService(db.Context);

        var result = await svc.ValidateAsync("OLD", 100m);

        Assert.False(result.IsValid);
        Assert.Contains("expired", result.Error);
    }

    [Fact]
    public async Task ValidateAsync_RedemptionLimitReached_ReturnsInvalid()
    {
        using var db = new SqliteTestDb();
        db.Context.Coupons.Add(new Coupon
        {
            Code = "ONEUSE",
            DiscountPercent = 10,
            MinOrderAmount = 0,
            IsActive = true,
            MaxRedemptions = 1,
            TimesRedeemed = 1
        });
        await db.Context.SaveChangesAsync();
        var svc = new CouponService(db.Context);

        var result = await svc.ValidateAsync("ONEUSE", 100m);

        Assert.False(result.IsValid);
        Assert.Contains("redemption limit", result.Error);
    }

    [Fact]
    public async Task ValidateAsync_Valid_ComputesDiscountAndFinalTotal()
    {
        using var db = new SqliteTestDb();
        db.Context.Coupons.Add(new Coupon { Code = "SAVE25", DiscountPercent = 25, MinOrderAmount = 0, IsActive = true });
        await db.Context.SaveChangesAsync();
        var svc = new CouponService(db.Context);

        var result = await svc.ValidateAsync("save25", 40m); // lowercase input, case-insensitive match

        Assert.True(result.IsValid);
        Assert.Equal(10m, result.DiscountAmount);
        Assert.Equal(30m, result.FinalTotal);
    }
}
