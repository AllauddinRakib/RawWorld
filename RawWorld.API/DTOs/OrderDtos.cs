namespace RawWorld.API.DTOs;

using System.ComponentModel.DataAnnotations;

/// <summary>
/// Supply either a saved <see cref="AddressId"/> from the address book or a one-off
/// <see cref="Address"/> string. The service resolves and validates whichever is given.
/// </summary>
public record PlaceOrderDto(
    [StringLength(500, MinimumLength = 5)] string? Address,
    int? AddressId,
    [StringLength(40)] string? CouponCode);

public record OrderStatusEntryDto(string Status, string? Note, DateTime ChangedAt);

public record OrderDto(int Id, decimal Subtotal, decimal DiscountAmount, string? CouponCode,
                       decimal Total, string Status, string PaymentStatus, string? Address,
                       DateTime CreatedAt, List<OrderItemDto> Items,
                       List<OrderStatusEntryDto> StatusHistory);

public record OrderItemDto(int ProductId, string ProductName, int Quantity, decimal UnitPrice,
                           string? ImageUrl);

public record PlaceOrderResult(OrderDto? Order, string? Error);

/// <summary>Outcome of pushing a past order's lines back into the cart.</summary>
public record ReorderResult(int AddedCount, List<string> Unavailable);

public record UpdateOrderStatusDto(
    [Required, StringLength(20)] string Status,
    [StringLength(200)] string? Note);
