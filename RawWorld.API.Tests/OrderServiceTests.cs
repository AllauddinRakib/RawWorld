namespace RawWorld.API.Tests;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.Models;
using RawWorld.API.Services;

public class OrderServiceTests
{
    private static Product MakeProduct(int stock, decimal price = 5.00m) => new()
    {
        Name = "Test Juice",
        Description = "Test",
        Price = price,
        StockQuantity = stock,
        IsActive = true
    };

    private static OrderService BuildService(AppDbContext db) =>
        new(db, new CartService(db), new CouponService(db));

    [Fact]
    public async Task PlaceOrderAsync_EmptyCart_ReturnsError()
    {
        using var db = new SqliteTestDb();
        var svc = BuildService(db.Context);

        var result = await svc.PlaceOrderAsync(userId: 1, address: "1 Test St", couponCode: null);

        Assert.Null(result.Order);
        Assert.Equal("Cart is empty", result.Error);
    }

    [Fact]
    public async Task PlaceOrderAsync_InsufficientStock_RejectsAndLeavesStockUntouched()
    {
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 2);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync(); // assigns product.Id before it's referenced below
        db.Context.CartItems.Add(new CartItem { UserId = 1, ProductId = product.Id, Quantity = 5 });
        await db.Context.SaveChangesAsync();

        var svc = BuildService(db.Context);
        var result = await svc.PlaceOrderAsync(userId: 1, address: "1 Test St", couponCode: null);

        Assert.Null(result.Order);
        Assert.Contains("2 left in stock", result.Error);

        var stockAfter = await db.NewContext().Products.FindAsync(product.Id);
        Assert.Equal(2, stockAfter!.StockQuantity);
    }

    [Fact]
    public async Task PlaceOrderAsync_Success_DecrementsStockAndClearsCart()
    {
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 10, price: 4.00m);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();
        db.Context.CartItems.Add(new CartItem { UserId = 1, ProductId = product.Id, Quantity = 3 });
        await db.Context.SaveChangesAsync();

        var svc = BuildService(db.Context);
        var result = await svc.PlaceOrderAsync(userId: 1, address: "1 Test St", couponCode: null);

        Assert.NotNull(result.Order);
        Assert.Equal(12.00m, result.Order!.Total);
        Assert.Equal("Pending", result.Order.Status);
        Assert.Single(result.Order.StatusHistory);

        using var verify = db.NewContext();
        Assert.Equal(7, (await verify.Products.FindAsync(product.Id))!.StockQuantity);
        Assert.Empty(await verify.CartItems.Where(c => c.UserId == 1).ToListAsync());
    }

    [Fact]
    public async Task PlaceOrderAsync_WithCoupon_AppliesDiscountAndRedeemsOnce()
    {
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 10, price: 10.00m);
        var coupon = new Coupon { Code = "SAVE10", DiscountPercent = 10, MinOrderAmount = 0, IsActive = true };
        db.Context.Products.Add(product);
        db.Context.Coupons.Add(coupon);
        await db.Context.SaveChangesAsync();
        db.Context.CartItems.Add(new CartItem { UserId = 1, ProductId = product.Id, Quantity = 2 });
        await db.Context.SaveChangesAsync();

        var svc = BuildService(db.Context);
        var result = await svc.PlaceOrderAsync(userId: 1, address: "1 Test St", couponCode: "save10");

        Assert.NotNull(result.Order);
        Assert.Equal(20.00m, result.Order!.Subtotal);
        Assert.Equal(2.00m, result.Order.DiscountAmount);
        Assert.Equal(18.00m, result.Order.Total);
        Assert.Equal("SAVE10", result.Order.CouponCode);

        using var verify = db.NewContext();
        Assert.Equal(1, (await verify.Coupons.FindAsync(coupon.Id))!.TimesRedeemed);
    }

    [Fact]
    public async Task PlaceOrderAsync_ConcurrentCheckouts_NeverOversell()
    {
        // Regression test for the exact bug fixed in OrderService: two requests
        // reading stock then writing it back can both "win" a race for the last
        // unit. The fix makes the decrement an atomic conditional UPDATE. This
        // mirrors the live load test run against the real API (5 concurrent
        // checkouts against 3 units of stock; exactly 3 succeeded).
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 3, price: 5.00m);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();

        const int shoppers = 5;
        for (var userId = 1; userId <= shoppers; userId++)
        {
            using var seedCtx = db.NewContext();
            seedCtx.CartItems.Add(new CartItem { UserId = userId, ProductId = product.Id, Quantity = 1 });
            await seedCtx.SaveChangesAsync();
        }

        var tasks = Enumerable.Range(1, shoppers).Select(async userId =>
        {
            using var ctx = db.NewContext();
            var svc = new OrderService(ctx, new CartService(ctx), new CouponService(ctx));
            return await svc.PlaceOrderAsync(userId, "1 Test St", couponCode: null);
        });

        var results = await Task.WhenAll(tasks);

        Assert.Equal(3, results.Count(r => r.Order != null));
        Assert.Equal(2, results.Count(r => r.Order == null));

        using var finalCtx = db.NewContext();
        var finalStock = (await finalCtx.Products.FindAsync(product.Id))!.StockQuantity;
        Assert.Equal(0, finalStock);
    }

    [Fact]
    public async Task CancelOrderAsync_RestoresStockAndRecordsHistory()
    {
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 10);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();
        db.Context.CartItems.Add(new CartItem { UserId = 1, ProductId = product.Id, Quantity = 4 });
        await db.Context.SaveChangesAsync();

        var svc = BuildService(db.Context);
        var placed = await svc.PlaceOrderAsync(1, "1 Test St", null);
        Assert.NotNull(placed.Order);

        var (success, error) = await svc.CancelOrderAsync(placed.Order!.Id, userId: 1);

        Assert.True(success);
        Assert.Null(error);

        using var verify = db.NewContext();
        Assert.Equal(10, (await verify.Products.FindAsync(product.Id))!.StockQuantity);
        var order = await verify.Orders.FindAsync(placed.Order.Id);
        Assert.Equal("Cancelled", order!.Status);
    }

    [Fact]
    public async Task CancelOrderAsync_AlreadyShipped_IsRejected()
    {
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 10);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();
        db.Context.CartItems.Add(new CartItem { UserId = 1, ProductId = product.Id, Quantity = 1 });
        await db.Context.SaveChangesAsync();

        var svc = BuildService(db.Context);
        var placed = await svc.PlaceOrderAsync(1, "1 Test St", null);
        await svc.UpdateStatusAsync(placed.Order!.Id, "Shipped");

        var (success, error) = await svc.CancelOrderAsync(placed.Order.Id, userId: 1);

        Assert.False(success);
        Assert.Contains("Shipped", error);
    }
}
