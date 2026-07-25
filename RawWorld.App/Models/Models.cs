namespace RawWorld.App.Models;

public record AuthResponse(string AccessToken, string RefreshToken, string Role);
public record RegisterRequest(string FullName, string Email, string Password);

public class ProductModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public string? ImageUrl { get; set; }
    public List<string> ImageUrls { get; set; } = [];
    public string? Category { get; set; }
    public int? CategoryId { get; set; }
    public double? AverageRating { get; set; }
    public int ReviewCount { get; set; }

    public bool InStock => Stock > 0;
    public string RatingText => AverageRating.HasValue
        ? $"★ {AverageRating:F1} ({ReviewCount})"
        : "No reviews yet";
}

public record PagedResult<T>(List<T> Items, int TotalCount, int Page, int PageSize);

public class CategoryModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int ProductCount { get; set; }
}

public class ReviewModel
{
    public int Id { get; set; }
    public string UserName { get; set; } = "";
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CartItemModel
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    public ProductModel? Product { get; set; }
}

public class CouponValidationModel
{
    public bool IsValid { get; set; }
    public string? Error { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal FinalTotal { get; set; }
}

public class OrderStatusEntryModel
{
    public string Status { get; set; } = "";
    public string? Note { get; set; }
    public DateTime ChangedAt { get; set; }

    public bool HasNote => !string.IsNullOrWhiteSpace(Note);
}

public class OrderModel
{
    public int Id { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DiscountAmount { get; set; }
    public string? CouponCode { get; set; }
    public decimal Total { get; set; }
    public string Status { get; set; } = "";
    public string PaymentStatus { get; set; } = "";
    public string? Address { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<OrderItemModel> Items { get; set; } = [];
    public List<OrderStatusEntryModel> StatusHistory { get; set; } = [];

    public bool CanCancel => Status is "Pending" or "Processing";
    public bool HasDiscount => DiscountAmount > 0;
}

public class OrderItemModel
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public class TopProductModel
{
    public int ProductId { get; set; }
    public string Name { get; set; } = "";
    public int UnitsSold { get; set; }
    public decimal Revenue { get; set; }
}

public class LowStockProductModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Stock { get; set; }
}

public class AdminDashboardModel
{
    public decimal TotalRevenue { get; set; }
    public int TotalOrders { get; set; }
    public Dictionary<string, int> OrdersByStatus { get; set; } = new();
    public List<TopProductModel> TopProducts { get; set; } = [];
    public List<LowStockProductModel> LowStockProducts { get; set; } = [];
}
