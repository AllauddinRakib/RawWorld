namespace RawWorld.API.Tests;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.Models;
using RawWorld.API.Services;

public class CartServiceTests
{
    private static async Task<Product> AddProductAsync(AppDbContext db, int stock = 10,
        decimal price = 5.00m, bool isActive = true)
    {
        var p = new Product
        {
            Name = "Test Juice",
            Description = "Test",
            Price = price,
            StockQuantity = stock,
            IsActive = isActive
        };
        db.Products.Add(p);
        await db.SaveChangesAsync();
        return p;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-5)]
    public async Task AddAsync_NonPositiveQuantity_IsRejectedAndNothingIsStored(int qty)
    {
        // The exploit this closes: a negative quantity used to be stored verbatim.
        // Checkout then computed `StockQuantity - (-5)`, which *raised* inventory and
        // passed the `StockQuantity >= Quantity` guard trivially, while the order
        // subtotal `price * quantity` went negative -- an arbitrarily discounted order.
        using var db = new SqliteTestDb();
        var product = await AddProductAsync(db.Context);
        var svc = new CartService(db.Context);

        var result = await svc.AddAsync(userId: 1, product.Id, qty);

        Assert.Equal(CartUpdateResult.InvalidQuantity, result);
        Assert.Empty(await db.NewContext().CartItems.ToListAsync());
    }

    [Fact]
    public async Task SetQuantityAsync_NegativeQuantity_IsRejected()
    {
        using var db = new SqliteTestDb();
        var product = await AddProductAsync(db.Context);
        var svc = new CartService(db.Context);
        await svc.AddAsync(1, product.Id, 2);

        var result = await svc.SetQuantityAsync(1, product.Id, -3);

        Assert.Equal(CartUpdateResult.InvalidQuantity, result);
        var line = await db.NewContext().CartItems.SingleAsync();
        Assert.Equal(2, line.Quantity);
    }

    [Fact]
    public async Task AddAsync_AccumulatesOntoExistingLine()
    {
        using var db = new SqliteTestDb();
        var product = await AddProductAsync(db.Context);
        var svc = new CartService(db.Context);

        await svc.AddAsync(1, product.Id, 2);
        var result = await svc.AddAsync(1, product.Id, 3);

        Assert.Equal(CartUpdateResult.Ok, result);
        Assert.Equal(5, (await db.NewContext().CartItems.SingleAsync()).Quantity);
    }

    [Fact]
    public async Task SetQuantityAsync_ReplacesRatherThanAccumulates()
    {
        using var db = new SqliteTestDb();
        var product = await AddProductAsync(db.Context);
        var svc = new CartService(db.Context);
        await svc.AddAsync(1, product.Id, 4);

        var result = await svc.SetQuantityAsync(1, product.Id, 2);

        Assert.Equal(CartUpdateResult.Ok, result);
        Assert.Equal(2, (await db.NewContext().CartItems.SingleAsync()).Quantity);
    }

    [Fact]
    public async Task AddAsync_BeyondAvailableStock_IsRejected()
    {
        using var db = new SqliteTestDb();
        var product = await AddProductAsync(db.Context, stock: 3);
        var svc = new CartService(db.Context);

        var result = await svc.AddAsync(1, product.Id, 4);

        Assert.Equal(CartUpdateResult.NotEnoughStock, result);
        Assert.Empty(await db.NewContext().CartItems.ToListAsync());
    }

    [Fact]
    public async Task AddAsync_AboveMaximumPerProduct_IsRejected()
    {
        using var db = new SqliteTestDb();
        var product = await AddProductAsync(db.Context, stock: 5000);
        var svc = new CartService(db.Context);

        var result = await svc.AddAsync(1, product.Id, ICartService.MaxQuantityPerProduct + 1);

        Assert.Equal(CartUpdateResult.InvalidQuantity, result);
    }

    [Fact]
    public async Task AddAsync_UnknownProduct_IsRejectedWithoutForeignKeyViolation()
    {
        using var db = new SqliteTestDb();
        var svc = new CartService(db.Context);

        var result = await svc.AddAsync(1, productId: 9999, qty: 1);

        Assert.Equal(CartUpdateResult.ProductUnavailable, result);
    }

    [Fact]
    public async Task AddAsync_SoftDeletedProduct_IsNotOrderable()
    {
        using var db = new SqliteTestDb();
        var product = await AddProductAsync(db.Context, isActive: false);
        var svc = new CartService(db.Context);

        var result = await svc.AddAsync(1, product.Id, 1);

        Assert.Equal(CartUpdateResult.ProductUnavailable, result);
    }

    [Fact]
    public async Task SaveForLaterAsync_MovesLineOutOfCart_AndBackAgain()
    {
        using var db = new SqliteTestDb();
        var product = await AddProductAsync(db.Context);
        var svc = new CartService(db.Context);
        await svc.AddAsync(1, product.Id, 3);

        Assert.True(await svc.SaveForLaterAsync(1, product.Id));
        Assert.Empty(await svc.GetCartAsync(1));
        Assert.Single(await svc.GetSavedAsync(1));

        Assert.Equal(CartUpdateResult.Ok, await svc.MoveToCartAsync(1, product.Id));
        Assert.Equal(3, (await svc.GetCartAsync(1)).Single().Quantity);
        Assert.Empty(await svc.GetSavedAsync(1));
    }

    [Fact]
    public async Task CartsAreScopedPerUser()
    {
        using var db = new SqliteTestDb();
        var product = await AddProductAsync(db.Context);
        var svc = new CartService(db.Context);

        await svc.AddAsync(userId: 1, product.Id, 2);

        Assert.Empty(await svc.GetCartAsync(userId: 2));
    }
}
