namespace RawWorld.API.Models;

/// <summary>A reusable delivery address in the customer's address book.</summary>
public class Address
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Label { get; set; } = "";
    public string RecipientName { get; set; } = "";
    public string Line1 { get; set; } = "";
    public string? Line2 { get; set; }
    public string City { get; set; } = "";
    public string Postcode { get; set; } = "";
    public string Country { get; set; } = "";
    public string? PhoneNumber { get; set; }
    public bool IsDefault { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public string ToSingleLine() =>
        string.Join(", ", new[] { RecipientName, Line1, Line2, City, Postcode, Country }
            .Where(p => !string.IsNullOrWhiteSpace(p)));
}

/// <summary>An in-app message for the customer, currently raised by order events.</summary>
public class Notification
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string Type { get; set; } = "Order";
    public int? OrderId { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>Backs the "recently viewed" rail. One row per user/product, refreshed on each view.</summary>
public class RecentlyViewedProduct
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int ProductId { get; set; }
    public DateTime ViewedAt { get; set; } = DateTime.UtcNow;
    public Product? Product { get; set; }
}

/// <summary>A cart line the customer parked for later. Kept separate from the active cart.</summary>
public class SavedCartItem
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int ProductId { get; set; }
    public int Quantity { get; set; } = 1;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public Product? Product { get; set; }
}
