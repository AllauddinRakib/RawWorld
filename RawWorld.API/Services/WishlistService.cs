namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
using RawWorld.API.Models;

public enum WishlistAddResult
{
    Ok,
    ProductUnavailable
}

public interface IWishlistService
{
    Task<List<ProductDto>> GetAsync(int userId);
    Task<WishlistAddResult> AddAsync(int userId, int productId);
    Task RemoveAsync(int userId, int productId);
}

public class WishlistService(AppDbContext db) : IWishlistService
{
    /// <summary>
    /// The whole wishlist is read with three queries regardless of its size: the
    /// rows, the products behind them, and one grouped ratings aggregate.
    /// </summary>
    public async Task<List<ProductDto>> GetAsync(int userId)
    {
        var productIds = await db.WishlistItems
            .Where(w => w.UserId == userId)
            .OrderByDescending(w => w.CreatedAt)
            .Select(w => w.ProductId)
            .ToListAsync();
        if (productIds.Count == 0) return [];

        var products = await db.Products
            .Include(p => p.Category)
            .Include(p => p.Images)
            .Where(p => productIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        var ratings = await db.ProductReviews
            .Where(r => productIds.Contains(r.ProductId))
            .GroupBy(r => r.ProductId)
            .Select(g => new { ProductId = g.Key, Avg = g.Average(r => (double)r.Rating), Count = g.Count() })
            .ToDictionaryAsync(r => r.ProductId);

        var result = new List<ProductDto>(productIds.Count);
        foreach (var id in productIds)
        {
            if (!products.TryGetValue(id, out var p)) continue;
            ratings.TryGetValue(id, out var rating);
            result.Add(new ProductDto(p.Id, p.Name, p.Description, p.Price, p.CompareAtPrice,
                p.StockQuantity, p.ImageUrl,
                [.. p.Images.OrderBy(i => i.SortOrder).Select(i => i.ImageUrl)],
                p.Category?.Name, p.CategoryId, rating?.Avg, rating?.Count ?? 0));
        }
        return result;
    }

    public async Task<WishlistAddResult> AddAsync(int userId, int productId)
    {
        // A soft-deleted product must not be saveable, and an unknown id would
        // otherwise surface as a foreign-key violation -> HTTP 500.
        if (!await db.Products.AnyAsync(p => p.Id == productId && p.IsActive))
            return WishlistAddResult.ProductUnavailable;

        if (await db.WishlistItems.AnyAsync(w => w.UserId == userId && w.ProductId == productId))
            return WishlistAddResult.Ok;

        var item = new WishlistItem { UserId = userId, ProductId = productId };
        db.WishlistItems.Add(item);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // A concurrent add won the unique index on (UserId, ProductId). The
            // product is on the wishlist either way, so this is still a success.
            db.Entry(item).State = EntityState.Detached;
        }
        return WishlistAddResult.Ok;
    }

    public async Task RemoveAsync(int userId, int productId)
    {
        var item = await db.WishlistItems
            .FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == productId);
        if (item == null) return;
        db.WishlistItems.Remove(item);
        await db.SaveChangesAsync();
    }
}
