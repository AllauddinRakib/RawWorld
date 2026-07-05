namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
using RawWorld.API.Models;

public interface IWishlistService
{
    Task<List<ProductDto>> GetAsync(int userId);
    Task AddAsync(int userId, int productId);
    Task RemoveAsync(int userId, int productId);
}

public class WishlistService(AppDbContext db, IProductService products) : IWishlistService
{
    public async Task<List<ProductDto>> GetAsync(int userId)
    {
        var productIds = await db.WishlistItems.Where(w => w.UserId == userId)
            .OrderByDescending(w => w.CreatedAt)
            .Select(w => w.ProductId).ToListAsync();

        var result = new List<ProductDto>();
        foreach (var id in productIds)
        {
            var p = await products.GetByIdAsync(id);
            if (p != null) result.Add(p);
        }
        return result;
    }

    public async Task AddAsync(int userId, int productId)
    {
        var exists = await db.WishlistItems.AnyAsync(w => w.UserId == userId && w.ProductId == productId);
        if (exists) return;
        db.WishlistItems.Add(new WishlistItem { UserId = userId, ProductId = productId });
        await db.SaveChangesAsync();
    }

    public async Task RemoveAsync(int userId, int productId)
    {
        var item = await db.WishlistItems.FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == productId);
        if (item == null) return;
        db.WishlistItems.Remove(item);
        await db.SaveChangesAsync();
    }
}
