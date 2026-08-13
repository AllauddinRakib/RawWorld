namespace RawWorld.API.Data;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Models;

public class AppDbContext(DbContextOptions<AppDbContext> opts) : DbContext(opts)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<ProductReview> ProductReviews => Set<ProductReview>();
    public DbSet<ReviewHelpfulVote> ReviewHelpfulVotes => Set<ReviewHelpfulVote>();
    public DbSet<WishlistItem> WishlistItems => Set<WishlistItem>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<SavedCartItem> SavedCartItems => Set<SavedCartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistories => Set<OrderStatusHistory>();
    public DbSet<Address> Addresses => Set<Address>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<RecentlyViewedProduct> RecentlyViewedProducts => Set<RecentlyViewedProduct>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<CartItem>()
         .HasIndex(c => new { c.UserId, c.ProductId })
         .IsUnique();

        m.Entity<SavedCartItem>()
         .HasIndex(s => new { s.UserId, s.ProductId })
         .IsUnique();

        m.Entity<WishlistItem>()
         .HasIndex(w => new { w.UserId, w.ProductId })
         .IsUnique();

        m.Entity<ProductReview>()
         .HasIndex(r => new { r.UserId, r.ProductId })
         .IsUnique();

        m.Entity<ReviewHelpfulVote>()
         .HasIndex(v => new { v.ReviewId, v.UserId })
         .IsUnique();

        m.Entity<RecentlyViewedProduct>()
         .HasIndex(v => new { v.UserId, v.ProductId })
         .IsUnique();

        m.Entity<Coupon>()
         .Property(c => c.Code)
         .HasMaxLength(40);
        m.Entity<Coupon>()
         .HasIndex(c => c.Code)
         .IsUnique();

        m.Entity<User>()
         .Property(u => u.Email)
         .HasMaxLength(255);
        m.Entity<User>()
         .HasIndex(u => u.Email)
         .IsUnique();
        m.Entity<User>()
         .Property(u => u.PhoneNumber)
         .HasMaxLength(30);

        m.Entity<RefreshToken>()
         .Property(r => r.TokenHash)
         .HasMaxLength(64);
        m.Entity<RefreshToken>()
         .HasIndex(r => r.TokenHash)
         .IsUnique();
        m.Entity<RefreshToken>()
         .HasIndex(r => r.FamilyId);

        m.Entity<Product>()
         .HasMany(p => p.Images)
         .WithOne(i => i.Product)
         .HasForeignKey(i => i.ProductId)
         .OnDelete(DeleteBehavior.Cascade);

        m.Entity<Order>()
         .HasMany(o => o.StatusHistory)
         .WithOne()
         .HasForeignKey(h => h.OrderId)
         .OnDelete(DeleteBehavior.Cascade);

        m.Entity<Address>()
         .HasIndex(a => a.UserId);

        m.Entity<Notification>()
         .HasIndex(n => new { n.UserId, n.IsRead });

        // Money columns default to decimal(65,30) on MySQL, which wastes space and
        // makes rounding behaviour depend on the provider. Pin them to 2dp.
        foreach (var property in m.Model.GetEntityTypes()
                     .SelectMany(t => t.GetProperties())
                     .Where(p => p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?)))
        {
            property.SetPrecision(18);
            property.SetScale(2);
        }
    }
}
