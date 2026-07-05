namespace RawWorld.API.DTOs;

using System.ComponentModel.DataAnnotations;

public record PlaceOrderDto(
    [Required, StringLength(500, MinimumLength = 5)] string Address,
    [StringLength(40)] string? CouponCode);

public record OrderStatusEntryDto(string Status, string? Note, DateTime ChangedAt);

public record OrderDto(int Id, decimal Subtotal, decimal DiscountAmount, string? CouponCode,
                       decimal Total, string Status, string PaymentStatus, string? Address,
                       DateTime CreatedAt, List<OrderItemDto> Items,
                       List<OrderStatusEntryDto> StatusHistory);

public record OrderItemDto(int ProductId, string ProductName, int Quantity, decimal UnitPrice);

public record PlaceOrderResult(OrderDto? Order, string? Error);
