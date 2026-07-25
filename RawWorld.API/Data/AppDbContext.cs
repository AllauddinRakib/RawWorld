namespace RawWorld.API.Data;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Models;
using System.Reflection.Emit;

public class AppDbContext(DbContextOptions<AppDbContext> opts) : DbContext(opts)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<ProductReview> ProductReviews => Set<ProductReview>();
    public DbSet<WishlistItem> WishlistItems => Set<WishlistItem>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderStatusHistory> OrderStatusHistories => Set<OrderStatusHistory>();

    protected override void OnModelCreating(ModelBuilder m)
    {
        m.Entity<CartItem>()
         .HasIndex(c => new { c.UserId, c.ProductId })
         .IsUnique();

        m.Entity<WishlistItem>()
         .HasIndex(w => new { w.UserId, w.ProductId })
         .IsUnique();

        m.Entity<ProductReview>()
         .HasIndex(r => new { r.UserId, r.ProductId })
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

        m.Entity<RefreshToken>()
         .Property(r => r.Token)
         .HasMaxLength(200);
        m.Entity<RefreshToken>()
         .HasIndex(r => r.Token)
         .IsUnique();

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
    }
}
