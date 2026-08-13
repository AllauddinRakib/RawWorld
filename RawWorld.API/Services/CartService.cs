namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.Models;

public enum CartUpdateResult
{
    Ok,
    InvalidQuantity,
    ProductUnavailable,
    NotEnoughStock
}

public interface ICartService
{
    /// <summary>Maximum units of a single product one cart may hold.</summary>
    const int MaxQuantityPerProduct = 100;

    Task<List<CartItem>> GetCartAsync(int userId);

    /// <summary>Adds <paramref name="qty"/> units on top of what is already in the cart.</summary>
    Task<CartUpdateResult> AddAsync(int userId, int productId, int qty);

    /// <summary>Sets the cart line to exactly <paramref name="qty"/> units.</summary>
    Task<CartUpdateResult> SetQuantityAsync(int userId, int productId, int qty);

    Task RemoveAsync(int userId, int productId);
    Task ClearAsync(int userId);

    Task<List<SavedCartItem>> GetSavedAsync(int userId);

    /// <summary>Moves a cart line into "saved for later".</summary>
    Task<bool> SaveForLaterAsync(int userId, int productId);

    /// <summary>Moves a saved line back into the active cart.</summary>
    Task<CartUpdateResult> MoveToCartAsync(int userId, int productId);

    Task RemoveSavedAsync(int userId, int productId);
}

public class CartService(AppDbContext db) : ICartService
{
    public Task<List<CartItem>> GetCartAsync(int userId) =>
        db.CartItems.Include(c => c.Product).Where(c => c.UserId == userId).ToListAsync();

    public Task<CartUpdateResult> AddAsync(int userId, int productId, int qty) =>
        WriteAsync(userId, productId, qty, absolute: false);

    public Task<CartUpdateResult> SetQuantityAsync(int userId, int productId, int qty) =>
        WriteAsync(userId, productId, qty, absolute: true);

    /// <summary>
    /// The single write path for cart lines. Every quantity that reaches the database
    /// passes through the guards here, so a caller that skips model validation still
    /// cannot store a non-positive or oversized quantity.
    ///
    /// This matters beyond input hygiene: checkout decrements stock with
    /// `StockQuantity - item.Quantity` and sums the order total from the same
    /// quantities, so a negative value would both inflate inventory and reduce the
    /// amount charged.
    /// </summary>
    private async Task<CartUpdateResult> WriteAsync(int userId, int productId, int qty, bool absolute)
    {
        if (qty < 1 || qty > ICartService.MaxQuantityPerProduct)
            return CartUpdateResult.InvalidQuantity;

        // A soft-deleted product (IsActive == false) must not be orderable, and an
        // unknown id would otherwise surface as a foreign-key violation -> HTTP 500.
        var product = await db.Products
            .Where(p => p.Id == productId && p.IsActive)
            .Select(p => new { p.Id, p.StockQuantity })
            .FirstOrDefaultAsync();
        if (product == null) return CartUpdateResult.ProductUnavailable;

        var item = await db.CartItems
            .FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId);

        var target = absolute ? qty : (item?.Quantity ?? 0) + qty;
        if (target > ICartService.MaxQuantityPerProduct) return CartUpdateResult.InvalidQuantity;
        if (target > product.StockQuantity) return CartUpdateResult.NotEnoughStock;

        if (item == null)
            db.CartItems.Add(new CartItem { UserId = userId, ProductId = productId, Quantity = target });
        else
            item.Quantity = target;

        await db.SaveChangesAsync();
        return CartUpdateResult.Ok;
    }

    public async Task RemoveAsync(int userId, int productId)
    {
        var item = await db.CartItems
            .FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId);
        if (item != null) { db.CartItems.Remove(item); await db.SaveChangesAsync(); }
    }

    public async Task ClearAsync(int userId)
    {
        db.CartItems.RemoveRange(db.CartItems.Where(c => c.UserId == userId));
        await db.SaveChangesAsync();
    }

    public Task<List<SavedCartItem>> GetSavedAsync(int userId) =>
        db.SavedCartItems.Include(s => s.Product)
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.CreatedAt)
            .ToListAsync();

    public async Task<bool> SaveForLaterAsync(int userId, int productId)
    {
        var item = await db.CartItems
            .FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId);
        if (item == null) return false;

        var existing = await db.SavedCartItems
            .FirstOrDefaultAsync(s => s.UserId == userId && s.ProductId == productId);

        if (existing == null)
            db.SavedCartItems.Add(new SavedCartItem
            {
                UserId = userId,
                ProductId = productId,
                Quantity = item.Quantity
            });
        else
            existing.Quantity = item.Quantity;

        db.CartItems.Remove(item);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<CartUpdateResult> MoveToCartAsync(int userId, int productId)
    {
        var saved = await db.SavedCartItems
            .FirstOrDefaultAsync(s => s.UserId == userId && s.ProductId == productId);
        if (saved == null) return CartUpdateResult.ProductUnavailable;

        // Goes through the same guarded write path, so a product that sold out or was
        // withdrawn while parked here is refused rather than silently re-added.
        var result = await WriteAsync(userId, productId, saved.Quantity, absolute: true);
        if (result != CartUpdateResult.Ok) return result;

        db.SavedCartItems.Remove(saved);
        await db.SaveChangesAsync();
        return CartUpdateResult.Ok;
    }

    public async Task RemoveSavedAsync(int userId, int productId)
    {
        var saved = await db.SavedCartItems
            .FirstOrDefaultAsync(s => s.UserId == userId && s.ProductId == productId);
        if (saved != null) { db.SavedCartItems.Remove(saved); await db.SaveChangesAsync(); }
    }
}
