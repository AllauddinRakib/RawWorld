namespace RawWorld.API.Data;

using BCrypt.Net;
using Microsoft.EntityFrameworkCore;
using RawWorld.API.Models;

public static class DbSeeder
{
    public static async Task SeedAsync(AppDbContext db)
    {
        if (!db.Categories.Any())
        {
            db.Categories.AddRange(
                new Category { Name = "Juices" },
                new Category { Name = "Smoothies" },
                new Category { Name = "Detox Drinks" }
            );
            await db.SaveChangesAsync();
        }

        if (!db.Users.Any(u => u.Role == "Admin"))
        {
            db.Users.Add(new User
            {
                FullName = "Admin User",
                Email = "admin@rawworld.com",
                PasswordHash = BCrypt.HashPassword("Admin@123"),
                Role = "Admin"
            });
            await db.SaveChangesAsync();
        }

        var demo = await db.Users.FirstOrDefaultAsync(u => u.Email == "demo@rawworld.com");
        if (demo == null)
        {
            demo = new User
            {
                FullName = "Demo Customer",
                Email = "demo@rawworld.com",
                PasswordHash = BCrypt.HashPassword("Demo@123"),
                Role = "Customer"
            };
            db.Users.Add(demo);
            await db.SaveChangesAsync();
        }

        if (!db.Products.Any())
        {
            var juices = await db.Categories.FirstAsync(c => c.Name == "Juices");
            var smoothies = await db.Categories.FirstAsync(c => c.Name == "Smoothies");
            var detox = await db.Categories.FirstAsync(c => c.Name == "Detox Drinks");

            var products = new List<Product>
            {
                NewProduct("Cold-Pressed Orange Juice", "100% fresh oranges, cold-pressed to preserve vitamin C. No added sugar.", 3.49m, 40, juices.Id, "orange-juice"),
                NewProduct("Apple & Ginger Juice", "Crisp apples with a spicy ginger kick, great for digestion.", 3.99m, 32, juices.Id, "apple-ginger"),
                NewProduct("Beetroot & Carrot Juice", "Earthy beetroot blended with sweet carrot for a nutrient-dense boost.", 4.29m, 18, juices.Id, "beet-carrot"),
                NewProduct("Pineapple Coconut Juice", "Tropical pineapple with creamy coconut water.", 3.79m, 25, juices.Id, "pineapple-coconut"),
                NewProduct("Mango Banana Smoothie", "Sweet mango and banana blended with oat milk.", 4.49m, 30, smoothies.Id, "mango-banana"),
                NewProduct("Berry Blast Smoothie", "Strawberries, blueberries and raspberries with Greek yoghurt.", 4.79m, 22, smoothies.Id, "berry-blast"),
                NewProduct("Peanut Butter Protein Smoothie", "Banana, peanut butter and whey protein for post-workout recovery.", 5.29m, 15, smoothies.Id, "pb-protein"),
                NewProduct("Green Detox Cleanse", "Kale, spinach, cucumber, celery and lemon. Our best-selling detox blend.", 4.99m, 20, detox.Id, "green-detox"),
                NewProduct("Charcoal Lemonade Detox", "Activated charcoal, lemon and agave for a gentle daily reset.", 4.59m, 8, detox.Id, "charcoal-lemonade"),
                NewProduct("Turmeric Ginger Shot", "Concentrated anti-inflammatory shot with turmeric, ginger and black pepper.", 2.49m, 60, detox.Id, "turmeric-shot"),
            };

            db.Products.AddRange(products);
            await db.SaveChangesAsync();

            db.ProductReviews.AddRange(
                new ProductReview { ProductId = products[0].Id, UserId = demo.Id, UserName = demo.FullName, Rating = 5, Comment = "So fresh, tastes like the orange itself!" },
                new ProductReview { ProductId = products[4].Id, UserId = demo.Id, UserName = demo.FullName, Rating = 4, Comment = "Great breakfast smoothie, a little sweet for me." },
                new ProductReview { ProductId = products[7].Id, UserId = demo.Id, UserName = demo.FullName, Rating = 5, Comment = "My go-to detox after a heavy weekend." }
            );
            await db.SaveChangesAsync();
        }

        if (!db.Coupons.Any())
        {
            db.Coupons.Add(new Coupon
            {
                Code = "WELCOME10",
                DiscountPercent = 10,
                MinOrderAmount = 10,
                IsActive = true
            });
            await db.SaveChangesAsync();
        }
    }

    private static Product NewProduct(string name, string description, decimal price, int stock, int categoryId, string imageSeed)
    {
        var imageUrl = $"https://picsum.photos/seed/{imageSeed}/600/600";
        return new Product
        {
            Name = name,
            Description = description,
            Price = price,
            StockQuantity = stock,
            CategoryId = categoryId,
            ImageUrl = imageUrl,
            Images =
            [
                new ProductImage { ImageUrl = imageUrl, SortOrder = 0 },
                new ProductImage { ImageUrl = $"https://picsum.photos/seed/{imageSeed}-2/600/600", SortOrder = 1 }
            ]
        };
    }
}
