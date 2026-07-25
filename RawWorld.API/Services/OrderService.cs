namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
using RawWorld.API.Models;

public interface IOrderService
{
    Task<PlaceOrderResult> PlaceOrderAsync(int userId, string address, string? couponCode);
    Task<List<OrderDto>> GetUserOrdersAsync(int userId);
    Task<List<OrderDto>> GetAllOrdersAsync();
    Task<OrderDto?> GetByIdAsync(int orderId, int userId, bool isAdmin);
    Task<bool> UpdateStatusAsync(int orderId, string status);
    Task<(bool success, string? error)> CancelOrderAsync(int orderId, int userId);
}

public class OrderService(AppDbContext db, ICartService cart, ICouponService coupons) : IOrderService
{
    public static readonly string[] ValidStatuses = ["Pending", "Processing", "Shipped", "Delivered", "Cancelled"];
    private static readonly string[] CancellableByCustomer = ["Pending", "Processing"];

    public async Task<PlaceOrderResult> PlaceOrderAsync(int userId, string address, string? couponCode)
    {
        var items = await cart.GetCartAsync(userId);
        if (items.Count == 0) return new PlaceOrderResult(null, "Cart is empty");

        var subtotal = items.Sum(i => i.Product!.Price * i.Quantity);
        decimal discount = 0;
        Coupon? redeemed = null;

        if (!string.IsNullOrWhiteSpace(couponCode))
        {
            redeemed = await coupons.FindRedeemableAsync(couponCode, subtotal);
            if (redeemed == null) return new PlaceOrderResult(null, "Coupon could not be applied");
            discount = Math.Round(subtotal * redeemed.DiscountPercent / 100m, 2);
        }

        var order = new Order
        {
            UserId = userId,
            Address = address,
            Subtotal = subtotal,
            DiscountAmount = discount,
            CouponCode = redeemed?.Code,
            TotalAmount = subtotal - discount,
            Items = items.Select(i => new OrderItem
            {
                ProductId = i.ProductId,
                Quantity = i.Quantity,
                UnitPrice = i.Product!.Price
            }).ToList(),
            StatusHistory = [new OrderStatusHistory { Status = "Pending", Note = "Order placed" }]
        };

        // Everything below runs in one transaction: stock is decremented with an atomic
        // conditional UPDATE (not a read-then-write) so two concurrent checkouts can't both
        // succeed against the same last unit of stock.
        await using var tx = await db.Database.BeginTransactionAsync();

        foreach (var item in items)
        {
            var affected = await db.Products
                .Where(p => p.Id == item.ProductId && p.StockQuantity >= item.Quantity)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity - item.Quantity));

            if (affected == 0)
            {
                var remaining = await db.Products.Where(p => p.Id == item.ProductId)
                    .Select(p => (int?)p.StockQuantity).FirstOrDefaultAsync() ?? 0;
                await tx.RollbackAsync();
                return new PlaceOrderResult(null, $"Only {remaining} left in stock for {item.Product!.Name}");
            }
        }

        if (redeemed != null)
        {
            var couponStillAvailable = await db.Coupons
                .Where(c => c.Id == redeemed.Id && (c.MaxRedemptions == null || c.TimesRedeemed < c.MaxRedemptions))
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.TimesRedeemed, c => c.TimesRedeemed + 1));

            if (couponStillAvailable == 0)
            {
                await tx.RollbackAsync();
                return new PlaceOrderResult(null, "This coupon just reached its redemption limit. Remove it and try again.");
            }
        }

        db.Orders.Add(order);
        await db.SaveChangesAsync();
        await cart.ClearAsync(userId);
        await tx.CommitAsync();

        return new PlaceOrderResult(ToDto(order), null);
    }

    public async Task<List<OrderDto>> GetUserOrdersAsync(int userId) =>
        (await FullQuery().Where(o => o.UserId == userId).OrderByDescending(o => o.CreatedAt).ToListAsync())
            .Select(ToDto).ToList();

    public async Task<List<OrderDto>> GetAllOrdersAsync() =>
        (await FullQuery().OrderByDescending(o => o.CreatedAt).ToListAsync())
            .Select(ToDto).ToList();

    public async Task<OrderDto?> GetByIdAsync(int orderId, int userId, bool isAdmin)
    {
        var order = await FullQuery().FirstOrDefaultAsync(o => o.Id == orderId);
        if (order == null) return null;
        if (!isAdmin && order.UserId != userId) return null;
        return ToDto(order);
    }

    public async Task<bool> UpdateStatusAsync(int orderId, string status)
    {
        if (!ValidStatuses.Contains(status)) return false;
        var o = await db.Orders.Include(o => o.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == orderId);
        if (o == null) return false;

        await using var tx = await db.Database.BeginTransactionAsync();

        if (status == "Cancelled" && o.Status != "Cancelled")
            await RestoreStockAsync(o);

        o.Status = status; o.UpdatedAt = DateTime.UtcNow;
        db.OrderStatusHistories.Add(new OrderStatusHistory { OrderId = orderId, Status = status });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return true;
    }

    public async Task<(bool success, string? error)> CancelOrderAsync(int orderId, int userId)
    {
        var o = await db.Orders.Include(o => o.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);
        if (o == null) return (false, "Order not found");
        if (!CancellableByCustomer.Contains(o.Status))
            return (false, $"Orders that are '{o.Status}' can no longer be cancelled");

        await using var tx = await db.Database.BeginTransactionAsync();

        await RestoreStockAsync(o);
        o.Status = "Cancelled"; o.UpdatedAt = DateTime.UtcNow;
        db.OrderStatusHistories.Add(new OrderStatusHistory { OrderId = orderId, Status = "Cancelled", Note = "Cancelled by customer" });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return (true, null);
    }

    private async Task RestoreStockAsync(Order o)
    {
        foreach (var item in o.Items)
            await db.Products.Where(p => p.Id == item.ProductId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity + item.Quantity));
    }

    private IQueryable<Order> FullQuery() =>
        db.Orders
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .Include(o => o.StatusHistory);

    private static OrderDto ToDto(Order o) => new(
        o.Id, o.Subtotal, o.DiscountAmount, o.CouponCode, o.TotalAmount, o.Status,
        o.PaymentStatus, o.Address, o.CreatedAt,
        o.Items.Select(i => new OrderItemDto(i.ProductId, i.Product?.Name ?? "", i.Quantity, i.UnitPrice)).ToList(),
        o.StatusHistory.OrderBy(h => h.ChangedAt)
            .Select(h => new OrderStatusEntryDto(h.Status, h.Note, h.ChangedAt)).ToList()
    );
}
