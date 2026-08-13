namespace RawWorld.API.Tests;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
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
        new(db, new CartService(db), new CouponService(db), new NotificationService(db));

    private static PlaceOrderDto Order(string? coupon = null) =>
        new("1 Test St", null, coupon);

    /// <summary>
    /// Seeds a cart line directly. Bypassing CartService is deliberate: these tests are
    /// about checkout, and CartService's own guards are covered in CartServiceTests.
    /// </summary>
    private static async Task AddCartLineAsync(AppDbContext db, int userId, int productId, int qty)
    {
        db.CartItems.Add(new CartItem { UserId = userId, ProductId = productId, Quantity = qty });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task PlaceOrderAsync_EmptyCart_ReturnsError()
    {
        using var db = new SqliteTestDb();
        var svc = BuildService(db.Context);

        var result = await svc.PlaceOrderAsync(userId: 1, Order());

        Assert.Null(result.Order);
        Assert.Equal("Cart is empty", result.Error);
    }

    [Fact]
    public async Task PlaceOrderAsync_WithoutAnyAddress_IsRejected()
    {
        using var db = new SqliteTestDb();
        var svc = BuildService(db.Context);

        var result = await svc.PlaceOrderAsync(1, new PlaceOrderDto(null, null, null));

        Assert.Null(result.Order);
        Assert.Contains("address", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PlaceOrderAsync_WithAnotherUsersSavedAddress_IsRejected()
    {
        // Address ids are caller-supplied, so the lookup is scoped to the caller.
        // Otherwise user 2 could post user 1's address id and have it copied onto
        // their own order.
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 5);
        db.Context.Products.Add(product);
        db.Context.Addresses.Add(new Address
        {
            UserId = 1,
            Label = "Home",
            RecipientName = "User One",
            Line1 = "1 Private Road",
            City = "London",
            Postcode = "N1 1AA",
            Country = "UK"
        });
        await db.Context.SaveChangesAsync();
        await AddCartLineAsync(db.Context, userId: 2, product.Id, 1);

        var svc = BuildService(db.Context);
        var result = await svc.PlaceOrderAsync(userId: 2, new PlaceOrderDto(null, AddressId: 1, null));

        Assert.Null(result.Order);
    }

    [Fact]
    public async Task PlaceOrderAsync_InsufficientStock_RejectsAndLeavesStockUntouched()
    {
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 2);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();
        await AddCartLineAsync(db.Context, 1, product.Id, 5);

        var svc = BuildService(db.Context);
        var result = await svc.PlaceOrderAsync(userId: 1, Order());

        Assert.Null(result.Order);
        Assert.Contains("2 left in stock", result.Error);

        var stockAfter = await db.NewContext().Products.FindAsync(product.Id);
        Assert.Equal(2, stockAfter!.StockQuantity);
    }

    [Fact]
    public async Task PlaceOrderAsync_NegativeCartLine_IsRefusedBeforeTouchingStock()
    {
        // Belt and braces against the cart exploit: even if a bad quantity reached the
        // database some other way, checkout must not turn it into money or inventory.
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 10, price: 10.00m);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();
        await AddCartLineAsync(db.Context, 1, product.Id, -5);

        var svc = BuildService(db.Context);
        var result = await svc.PlaceOrderAsync(userId: 1, Order());

        Assert.Null(result.Order);
        Assert.Equal(10, (await db.NewContext().Products.FindAsync(product.Id))!.StockQuantity);
    }

    [Fact]
    public async Task PlaceOrderAsync_Success_DecrementsStockAndClearsCart()
    {
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 10, price: 4.00m);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();
        await AddCartLineAsync(db.Context, 1, product.Id, 3);

        var svc = BuildService(db.Context);
        var result = await svc.PlaceOrderAsync(userId: 1, Order());

        Assert.NotNull(result.Order);
        Assert.Equal(12.00m, result.Order!.Total);
        Assert.Equal("Pending", result.Order.Status);
        Assert.Single(result.Order.StatusHistory);

        using var verify = db.NewContext();
        Assert.Equal(7, (await verify.Products.FindAsync(product.Id))!.StockQuantity);
        Assert.Empty(await verify.CartItems.Where(c => c.UserId == 1).ToListAsync());
    }

    [Fact]
    public async Task PlaceOrderAsync_RaisesANotificationForTheBuyer()
    {
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 5);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();
        await AddCartLineAsync(db.Context, 7, product.Id, 1);

        var svc = BuildService(db.Context);
        var result = await svc.PlaceOrderAsync(userId: 7, Order());

        var notification = await db.NewContext().Notifications.SingleAsync();
        Assert.Equal(7, notification.UserId);
        Assert.Equal(result.Order!.Id, notification.OrderId);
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
        await AddCartLineAsync(db.Context, 1, product.Id, 2);

        var svc = BuildService(db.Context);
        var result = await svc.PlaceOrderAsync(userId: 1, Order(coupon: "save10"));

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
            await AddCartLineAsync(seedCtx, userId, product.Id, 1);
        }

        var tasks = Enumerable.Range(1, shoppers).Select(async userId =>
        {
            using var ctx = db.NewContext();
            return await BuildService(ctx).PlaceOrderAsync(userId, Order());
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
        await AddCartLineAsync(db.Context, 1, product.Id, 4);

        var svc = BuildService(db.Context);
        var placed = await svc.PlaceOrderAsync(1, Order());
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
        await AddCartLineAsync(db.Context, 1, product.Id, 1);

        var svc = BuildService(db.Context);
        var placed = await svc.PlaceOrderAsync(1, Order());
        await svc.UpdateStatusAsync(placed.Order!.Id, "Shipped", null);

        var (success, error) = await svc.CancelOrderAsync(placed.Order.Id, userId: 1);

        Assert.False(success);
        Assert.Contains("Shipped", error);
    }

    [Fact]
    public async Task CancelOrderAsync_ForSomeoneElsesOrder_IsRejected()
    {
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 10);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();
        await AddCartLineAsync(db.Context, 1, product.Id, 2);

        var svc = BuildService(db.Context);
        var placed = await svc.PlaceOrderAsync(1, Order());

        var (success, _) = await svc.CancelOrderAsync(placed.Order!.Id, userId: 2);

        Assert.False(success);
        Assert.Equal("Pending", (await db.NewContext().Orders.FindAsync(placed.Order.Id))!.Status);
    }

    [Fact]
    public async Task UpdateStatusAsync_CannotReviveACancelledOrder()
    {
        // Cancelling restores stock. Moving the order back to an active state would
        // leave those units credited without ever being re-decremented, so the
        // transition is refused outright.
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 10);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();
        await AddCartLineAsync(db.Context, 1, product.Id, 3);

        var svc = BuildService(db.Context);
        var placed = await svc.PlaceOrderAsync(1, Order());
        await svc.CancelOrderAsync(placed.Order!.Id, 1);

        var (success, error) = await svc.UpdateStatusAsync(placed.Order.Id, "Processing", null);

        Assert.False(success);
        Assert.Contains("Cancelled", error);
        Assert.Equal(10, (await db.NewContext().Products.FindAsync(product.Id))!.StockQuantity);
    }

    [Fact]
    public async Task UpdateStatusAsync_CannotSkipStraightToDelivered()
    {
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 10);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();
        await AddCartLineAsync(db.Context, 1, product.Id, 1);

        var svc = BuildService(db.Context);
        var placed = await svc.PlaceOrderAsync(1, Order());

        var (success, _) = await svc.UpdateStatusAsync(placed.Order!.Id, "Delivered", null);

        Assert.False(success);
    }

    [Fact]
    public async Task UpdateStatusAsync_UnknownStatus_IsRejected()
    {
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 10);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();
        await AddCartLineAsync(db.Context, 1, product.Id, 1);

        var svc = BuildService(db.Context);
        var placed = await svc.PlaceOrderAsync(1, Order());

        var (success, _) = await svc.UpdateStatusAsync(placed.Order!.Id, "Refunded", null);

        Assert.False(success);
    }

    [Fact]
    public async Task ConcurrentCancels_RestoreStockExactlyOnce()
    {
        // The customer cancelling while an admin cancels used to let both pass the
        // status check and both credit the stock back, duplicating inventory.
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 10);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();
        await AddCartLineAsync(db.Context, 1, product.Id, 4);

        var placed = await BuildService(db.Context).PlaceOrderAsync(1, Order());
        var orderId = placed.Order!.Id;
        Assert.Equal(6, (await db.NewContext().Products.FindAsync(product.Id))!.StockQuantity);

        var attempts = Enumerable.Range(0, 4).Select(async i =>
        {
            using var ctx = db.NewContext();
            var svc = BuildService(ctx);
            return i % 2 == 0
                ? await svc.CancelOrderAsync(orderId, 1)
                : await svc.UpdateStatusAsync(orderId, "Cancelled", null);
        });

        var results = await Task.WhenAll(attempts);

        Assert.Equal(1, results.Count(r => r.Item1));
        Assert.Equal(10, (await db.NewContext().Products.FindAsync(product.Id))!.StockQuantity);
    }

    [Fact]
    public async Task ReorderAsync_PutsPastLinesBackInTheCart()
    {
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 10);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();
        await AddCartLineAsync(db.Context, 1, product.Id, 2);

        var svc = BuildService(db.Context);
        var placed = await svc.PlaceOrderAsync(1, Order());

        var result = await svc.ReorderAsync(placed.Order!.Id, userId: 1);

        Assert.NotNull(result);
        Assert.Equal(1, result!.AddedCount);
        Assert.Empty(result.Unavailable);
        Assert.Equal(2, (await db.NewContext().CartItems.SingleAsync(c => c.UserId == 1)).Quantity);
    }

    [Fact]
    public async Task ReorderAsync_ForSomeoneElsesOrder_ReturnsNull()
    {
        using var db = new SqliteTestDb();
        var product = MakeProduct(stock: 10);
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();
        await AddCartLineAsync(db.Context, 1, product.Id, 1);

        var svc = BuildService(db.Context);
        var placed = await svc.PlaceOrderAsync(1, Order());

        Assert.Null(await svc.ReorderAsync(placed.Order!.Id, userId: 2));
    }
}
