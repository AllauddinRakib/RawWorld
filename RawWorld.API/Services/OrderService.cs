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

        foreach (var item in items)
        {
            if (item.Product!.StockQuantity < item.Quantity)
                return new PlaceOrderResult(null, $"Only {item.Product.StockQuantity} left in stock for {item.Product.Name}");
        }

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

        foreach (var item in items)
            item.Product!.StockQuantity -= item.Quantity;

        if (redeemed != null)
            redeemed.TimesRedeemed++;

        db.Orders.Add(order);
        await db.SaveChangesAsync();
        await cart.ClearAsync(userId);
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

        if (status == "Cancelled" && o.Status != "Cancelled")
            RestoreStock(o);

        o.Status = status; o.UpdatedAt = DateTime.UtcNow;
        db.OrderStatusHistories.Add(new OrderStatusHistory { OrderId = orderId, Status = status });
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<(bool success, string? error)> CancelOrderAsync(int orderId, int userId)
    {
        var o = await db.Orders.Include(o => o.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);
        if (o == null) return (false, "Order not found");
        if (!CancellableByCustomer.Contains(o.Status))
            return (false, $"Orders that are '{o.Status}' can no longer be cancelled");

        RestoreStock(o);
        o.Status = "Cancelled"; o.UpdatedAt = DateTime.UtcNow;
        db.OrderStatusHistories.Add(new OrderStatusHistory { OrderId = orderId, Status = "Cancelled", Note = "Cancelled by customer" });
        await db.SaveChangesAsync();
        return (true, null);
    }

    private static void RestoreStock(Order o)
    {
        foreach (var item in o.Items)
            if (item.Product != null) item.Product.StockQuantity += item.Quantity;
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
