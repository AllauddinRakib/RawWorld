namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
using RawWorld.API.Models;

public interface IOrderService
{
    Task<PlaceOrderResult> PlaceOrderAsync(int userId, PlaceOrderDto dto);
    Task<List<OrderDto>> GetUserOrdersAsync(int userId);
    Task<List<OrderDto>> GetAllOrdersAsync();
    Task<OrderDto?> GetByIdAsync(int orderId, int userId, bool isAdmin);
    Task<(bool success, string? error)> UpdateStatusAsync(int orderId, string status, string? note);
    Task<(bool success, string? error)> CancelOrderAsync(int orderId, int userId);
    Task<ReorderResult?> ReorderAsync(int orderId, int userId);
}

public class OrderService(AppDbContext db, ICartService cart, ICouponService coupons,
    INotificationService notifications) : IOrderService
{
    public static readonly string[] ValidStatuses =
        ["Pending", "Processing", "Shipped", "Delivered", "Cancelled"];

    private static readonly string[] CancellableByCustomer = ["Pending", "Processing"];

    /// <summary>
    /// The order lifecycle, as "which states may move into this state". Anything not
    /// listed is refused, which is what stops an order being walked backwards --
    /// notably Cancelled -> Processing, which previously left the stock restored at
    /// cancellation credited permanently.
    /// </summary>
    private static readonly Dictionary<string, string[]> AllowedPredecessors = new()
    {
        ["Processing"] = ["Pending"],
        ["Shipped"] = ["Pending", "Processing"],
        ["Delivered"] = ["Shipped"],
        ["Cancelled"] = ["Pending", "Processing"]
    };

    public async Task<PlaceOrderResult> PlaceOrderAsync(int userId, PlaceOrderDto dto)
    {
        var address = await ResolveAddressAsync(userId, dto);
        if (address == null)
            return new PlaceOrderResult(null, "A delivery address is required.");

        var items = await cart.GetCartAsync(userId);
        if (items.Count == 0) return new PlaceOrderResult(null, "Cart is empty");

        // Defence in depth: CartService already refuses non-positive quantities, but an
        // order is where a bad quantity would turn into money and inventory movement.
        if (items.Any(i => i.Quantity < 1 || i.Product == null))
            return new PlaceOrderResult(null, "Your cart contains an invalid line. Please review it and try again.");

        var subtotal = items.Sum(i => i.Product!.Price * i.Quantity);
        decimal discount = 0;
        Coupon? redeemed = null;

        if (!string.IsNullOrWhiteSpace(dto.CouponCode))
        {
            redeemed = await coupons.FindRedeemableAsync(dto.CouponCode, subtotal);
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

        await notifications.CreateAsync(userId, $"Order #{order.Id} confirmed",
            $"We've received your order of {order.Items.Count} item(s), total £{order.TotalAmount:F2}.",
            "Order", order.Id);

        return new PlaceOrderResult(ToDto(order), null);
    }

    /// <summary>
    /// Resolves the delivery address. A saved address is looked up scoped to the caller,
    /// so passing someone else's address id yields nothing rather than leaking it into
    /// the order record.
    /// </summary>
    private async Task<string?> ResolveAddressAsync(int userId, PlaceOrderDto dto)
    {
        if (dto.AddressId is int id)
        {
            var saved = await db.Addresses.FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);
            return saved?.ToSingleLine();
        }

        var text = dto.Address?.Trim();
        return string.IsNullOrWhiteSpace(text) ? null : text;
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

    public async Task<(bool success, string? error)> UpdateStatusAsync(int orderId, string status, string? note)
    {
        if (!ValidStatuses.Contains(status))
            return (false, $"'{status}' is not a valid order status.");

        if (!AllowedPredecessors.TryGetValue(status, out var from))
            return (false, $"Orders cannot be moved back to '{status}'.");

        return await TransitionAsync(orderId, userId: null, status, from,
            note ?? $"Status changed to {status}");
    }

    public async Task<(bool success, string? error)> CancelOrderAsync(int orderId, int userId) =>
        await TransitionAsync(orderId, userId, "Cancelled", CancellableByCustomer, "Cancelled by customer");

    /// <summary>
    /// Moves an order to <paramref name="toStatus"/>, but only from one of
    /// <paramref name="allowedFrom"/>, as a single conditional UPDATE.
    ///
    /// The check and the write being one statement is the point: the previous
    /// read-then-write let a customer cancel and an admin cancel run concurrently,
    /// with both passing the status check and both restoring stock. Now exactly one
    /// caller can observe a non-zero row count, so the stock is only ever put back once.
    /// </summary>
    private async Task<(bool, string?)> TransitionAsync(int orderId, int? userId, string toStatus,
        string[] allowedFrom, string note)
    {
        await using var tx = await db.Database.BeginTransactionAsync();

        var target = db.Orders.Where(o => o.Id == orderId && allowedFrom.Contains(o.Status));
        if (userId is int owner) target = target.Where(o => o.UserId == owner);

        var affected = await target
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, toStatus)
                .SetProperty(o => o.UpdatedAt, DateTime.UtcNow));

        if (affected == 0)
        {
            await tx.RollbackAsync();
            return (false, await ExplainRefusalAsync(orderId, userId, toStatus));
        }

        if (toStatus == "Cancelled")
        {
            var lines = await db.OrderItems.Where(i => i.OrderId == orderId)
                .Select(i => new { i.ProductId, i.Quantity }).ToListAsync();

            foreach (var line in lines)
                await db.Products.Where(p => p.Id == line.ProductId)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity,
                        p => p.StockQuantity + line.Quantity));
        }

        db.OrderStatusHistories.Add(new OrderStatusHistory
        {
            OrderId = orderId,
            Status = toStatus,
            Note = note
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        var ownerId = await db.Orders.Where(o => o.Id == orderId).Select(o => o.UserId).FirstOrDefaultAsync();
        if (ownerId != 0)
            await notifications.CreateAsync(ownerId, $"Order #{orderId} is now {toStatus}",
                note, "Order", orderId);

        return (true, null);
    }

    private async Task<string> ExplainRefusalAsync(int orderId, int? userId, string toStatus)
    {
        var q = db.Orders.Where(o => o.Id == orderId);
        if (userId is int owner) q = q.Where(o => o.UserId == owner);

        var current = await q.Select(o => o.Status).FirstOrDefaultAsync();

        return current == null
            ? "Order not found"
            : $"An order that is '{current}' cannot be moved to '{toStatus}'.";
    }

    public async Task<ReorderResult?> ReorderAsync(int orderId, int userId)
    {
        var lines = await db.OrderItems
            .Where(i => i.OrderId == orderId && i.Order!.UserId == userId)
            .Select(i => new { i.ProductId, i.Quantity, Name = i.Product!.Name })
            .ToListAsync();

        if (lines.Count == 0) return null;

        var added = 0;
        var unavailable = new List<string>();

        foreach (var line in lines)
        {
            // Reuses the cart's own guards, so a discontinued or out-of-stock product
            // is reported rather than forced into the cart.
            var result = await cart.AddAsync(userId, line.ProductId, line.Quantity);
            if (result == CartUpdateResult.Ok) added++;
            else unavailable.Add(line.Name);
        }

        return new ReorderResult(added, unavailable);
    }

    private IQueryable<Order> FullQuery() =>
        db.Orders
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .Include(o => o.StatusHistory);

    private static OrderDto ToDto(Order o) => new(
        o.Id, o.Subtotal, o.DiscountAmount, o.CouponCode, o.TotalAmount, o.Status,
        o.PaymentStatus, o.Address, o.CreatedAt,
        o.Items.Select(i => new OrderItemDto(i.ProductId, i.Product?.Name ?? "", i.Quantity,
            i.UnitPrice, i.Product?.ImageUrl)).ToList(),
        o.StatusHistory.OrderBy(h => h.ChangedAt)
            .Select(h => new OrderStatusEntryDto(h.Status, h.Note, h.ChangedAt)).ToList()
    );
}
