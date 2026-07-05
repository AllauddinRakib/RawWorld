namespace RawWorld.API.Tests;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Models;
using RawWorld.API.Services;

public class CategoryServiceTests
{
    [Fact]
    public async Task DeleteAsync_UncategorizesProductsInsteadOfBlocking()
    {
        using var db = new SqliteTestDb();
        var category = new Category { Name = "Juices" };
        db.Context.Categories.Add(category);
        await db.Context.SaveChangesAsync();

        var product = new Product { Name = "Orange Juice", Description = "x", Price = 1m, StockQuantity = 1, CategoryId = category.Id };
        db.Context.Products.Add(product);
        await db.Context.SaveChangesAsync();

        var svc = new CategoryService(db.Context);
        var deleted = await svc.DeleteAsync(category.Id);

        Assert.True(deleted);

        using var verify = db.NewContext();
        Assert.Null(await verify.Categories.FindAsync(category.Id));
        Assert.Null((await verify.Products.FindAsync(product.Id))!.CategoryId);
    }

    [Fact]
    public async Task DeleteAsync_UnknownId_ReturnsFalse()
    {
        using var db = new SqliteTestDb();
        var svc = new CategoryService(db.Context);

        Assert.False(await svc.DeleteAsync(999));
    }

    [Fact]
    public async Task GetAllAsync_ReturnsAccurateProductCounts()
    {
        using var db = new SqliteTestDb();
        var category = new Category { Name = "Smoothies" };
        db.Context.Categories.Add(category);
        await db.Context.SaveChangesAsync();
        db.Context.Products.AddRange(
            new Product { Name = "A", Description = "x", Price = 1m, StockQuantity = 1, CategoryId = category.Id, IsActive = true },
            new Product { Name = "B", Description = "x", Price = 1m, StockQuantity = 1, CategoryId = category.Id, IsActive = true },
            new Product { Name = "C (inactive)", Description = "x", Price = 1m, StockQuantity = 1, CategoryId = category.Id, IsActive = false });
        await db.Context.SaveChangesAsync();

        var svc = new CategoryService(db.Context);
        var result = await svc.GetAllAsync();

        Assert.Equal(2, result.Single(c => c.Id == category.Id).ProductCount);
    }
}
