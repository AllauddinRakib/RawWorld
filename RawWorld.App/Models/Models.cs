namespace RawWorld.App.Models;

public record AuthResponse(string AccessToken, string RefreshToken, string Role);
public record RegisterRequest(string FullName, string Email, string Password);

public class ProductModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Price { get; set; }
    public decimal? CompareAtPrice { get; set; }
    public int Stock { get; set; }
    public string? ImageUrl { get; set; }
    public List<string> ImageUrls { get; set; } = [];
    public string? Category { get; set; }
    public int? CategoryId { get; set; }
    public double? AverageRating { get; set; }
    public int ReviewCount { get; set; }

    public bool InStock => Stock > 0;
    public bool IsLowStock => Stock is > 0 and <= 5;
    public string StockText => Stock switch
    {
        <= 0 => "Out of stock",
        <= 5 => $"Only {Stock} left",
        _ => "In stock"
    };

    public string RatingText => AverageRating.HasValue
        ? $"★ {AverageRating:F1} ({ReviewCount})"
        : "No reviews yet";

    public string PriceText => $"£{Price:F2}";

    /// <summary>True when a genuine saving is on offer, which drives the deal badge.</summary>
    public bool IsOnOffer => CompareAtPrice.HasValue && CompareAtPrice > Price;
    public string CompareAtPriceText => CompareAtPrice.HasValue ? $"£{CompareAtPrice:F2}" : "";
    public int DiscountPercent => IsOnOffer
        ? (int)Math.Round((CompareAtPrice!.Value - Price) / CompareAtPrice.Value * 100)
        : 0;
    public string DiscountText => IsOnOffer ? $"-{DiscountPercent}%" : "";

    /// <summary>First gallery image, falling back to the primary image.</summary>
    public string? PrimaryImage => ImageUrls.Count > 0 ? ImageUrls[0] : ImageUrl;
    public bool HasImage => !string.IsNullOrWhiteSpace(PrimaryImage);
}

public record PagedResult<T>(List<T> Items, int TotalCount, int Page, int PageSize);

public class CategoryModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int ProductCount { get; set; }

    public string DisplayName => ProductCount > 0 ? $"{Name} ({ProductCount})" : Name;
}

public class ReviewModel
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string UserName { get; set; } = "";
    public int Rating { get; set; }
    public string? Comment { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public bool IsVerifiedPurchase { get; set; }
    public int HelpfulCount { get; set; }

    public string Stars => new('★', Math.Clamp(Rating, 0, 5)) + new string('☆', 5 - Math.Clamp(Rating, 0, 5));
    public string DateText => CreatedAt.ToLocalTime().ToString("d MMM yyyy");
    public bool HasComment => !string.IsNullOrWhiteSpace(Comment);
    public string HelpfulText => HelpfulCount > 0 ? $"👍 {HelpfulCount}" : "👍 Helpful";
    public bool WasEdited => UpdatedAt.HasValue;
}

public class RatingBucketModel
{
    public int Stars { get; set; }
    public int Count { get; set; }

    public string Label => $"{Stars}★";

    /// <summary>Bar width as a fraction of the largest bucket; set by the view model.</summary>
    public double Fraction { get; set; }
}

public class ReviewSummaryModel
{
    public double? Average { get; set; }
    public int Total { get; set; }
    public List<RatingBucketModel> Buckets { get; set; } = [];
    public List<ReviewModel> Reviews { get; set; } = [];

    public string AverageText => Average.HasValue ? $"{Average:F1}" : "—";
    public string TotalText => Total == 1 ? "1 review" : $"{Total} reviews";
}

public class SearchSuggestionModel
{
    public string Text { get; set; } = "";
    public string Type { get; set; } = "";
    public int? ProductId { get; set; }
    public int? CategoryId { get; set; }

    public string Icon => Type == "Category" ? "🏷" : "🔍";
}

public class CartItemModel
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    public ProductModel? Product { get; set; }

    public decimal LineTotal => (Product?.Price ?? 0) * Quantity;
    public string LineTotalText => $"£{LineTotal:F2}";
    public string Name => Product?.Name ?? "";
    public string? ImageUrl => Product?.PrimaryImage;
    public bool CanDecrease => Quantity > 1;
}

public class SavedCartItemModel
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    public ProductModel? Product { get; set; }

    public string Name => Product?.Name ?? "";
    public string? ImageUrl => Product?.PrimaryImage;
    public string PriceText => Product?.PriceText ?? "";
}

public class CouponValidationModel
{
    public bool IsValid { get; set; }
    public string? Error { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal FinalTotal { get; set; }
}

public class AddressModel
{
    public int Id { get; set; }
    public string Label { get; set; } = "";
    public string RecipientName { get; set; } = "";
    public string Line1 { get; set; } = "";
    public string? Line2 { get; set; }
    public string City { get; set; } = "";
    public string Postcode { get; set; } = "";
    public string Country { get; set; } = "";
    public string? PhoneNumber { get; set; }
    public bool IsDefault { get; set; }
    public string SingleLine { get; set; } = "";

    public string DefaultBadge => IsDefault ? "Default" : "";
}

public class ProfileModel
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string? PhoneNumber { get; set; }
    public string Role { get; set; } = "";
    public DateTime MemberSince { get; set; }
    public int OrderCount { get; set; }
    public decimal TotalSpent { get; set; }

    public string MemberSinceText => $"Member since {MemberSince.ToLocalTime():MMMM yyyy}";
    public string TotalSpentText => $"£{TotalSpent:F2}";
    public string Initials => string.Concat(
        FullName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Take(2).Select(p => char.ToUpperInvariant(p[0])));
}

public class NotificationModel
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string Type { get; set; } = "";
    public int? OrderId { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }

    public bool IsUnread => !IsRead;
    public string WhenText => Humanise(DateTime.UtcNow - CreatedAt);
    public string Icon => Type switch
    {
        "Order" => "📦",
        "Promo" => "🏷",
        _ => "🔔"
    };

    private static string Humanise(TimeSpan age) => age switch
    {
        { TotalMinutes: < 1 } => "just now",
        { TotalMinutes: < 60 } => $"{(int)age.TotalMinutes}m ago",
        { TotalHours: < 24 } => $"{(int)age.TotalHours}h ago",
        { TotalDays: < 7 } => $"{(int)age.TotalDays}d ago",
        _ => $"{(int)(age.TotalDays / 7)}w ago"
    };
}

public class OrderStatusEntryModel
{
    public string Status { get; set; } = "";
    public string? Note { get; set; }
    public DateTime ChangedAt { get; set; }

    public bool HasNote => !string.IsNullOrWhiteSpace(Note);
    public string WhenText => ChangedAt.ToLocalTime().ToString("d MMM, HH:mm");
    public string Icon => Status switch
    {
        "Pending" => "🕐",
        "Processing" => "📋",
        "Shipped" => "🚚",
        "Delivered" => "✅",
        "Cancelled" => "✖",
        _ => "•"
    };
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
    public string TotalText => $"£{Total:F2}";
    public string SubtotalText => $"£{Subtotal:F2}";
    public string DiscountText => $"-£{DiscountAmount:F2}";
    public string PlacedText => CreatedAt.ToLocalTime().ToString("d MMM yyyy");
    public string ItemCountText => Items.Count == 1 ? "1 item" : $"{Items.Count} items";
    public string StatusColor => Status switch
    {
        "Delivered" => "#2E7D32",
        "Shipped" => "#1565C0",
        "Processing" => "#EF6C00",
        "Cancelled" => "#C62828",
        _ => "#616161"
    };
}

public class OrderItemModel
{
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public string? ImageUrl { get; set; }

    public decimal LineTotal => UnitPrice * Quantity;
    public string LineText => $"{Quantity} × £{UnitPrice:F2}";
    public string LineTotalText => $"£{LineTotal:F2}";
}

public record ReorderResultModel(int AddedCount, List<string> Unavailable);

public class TopProductModel
{
    public int ProductId { get; set; }
    public string Name { get; set; } = "";
    public int UnitsSold { get; set; }
    public decimal Revenue { get; set; }

    public string RevenueText => $"£{Revenue:F2}";
    public string UnitsText => $"{UnitsSold} sold";
}

public class LowStockProductModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Stock { get; set; }

    public string StockText => $"{Stock} left";
}

public class AdminDashboardModel
{
    public decimal TotalRevenue { get; set; }
    public int TotalOrders { get; set; }
    public Dictionary<string, int> OrdersByStatus { get; set; } = new();
    public List<TopProductModel> TopProducts { get; set; } = [];
    public List<LowStockProductModel> LowStockProducts { get; set; } = [];
}
