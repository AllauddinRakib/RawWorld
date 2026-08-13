namespace RawWorld.API.Data;

using BCrypt.Net;
using Microsoft.EntityFrameworkCore;
using RawWorld.API.Models;

public static class DbSeeder
{
    // Development-only convenience logins. These are also documented in the README;
    // SeedAccountsAsync refuses to create them outside Development precisely because
    // published credentials on a production database are an immediate takeover.
    public const string DevAdminEmail = "admin@rawworld.com";
    public const string DevAdminPassword = "Admin@123";
    public const string DevDemoEmail = "demo@rawworld.com";
    public const string DevDemoPassword = "Demo@123";

    /// <summary>
    /// Seeds data the application needs to function. Categories and the welcome coupon
    /// are always safe; the sample catalogue is a development aid.
    /// </summary>
    public static async Task SeedReferenceDataAsync(AppDbContext db, bool includeSampleCatalogue)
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

        if (includeSampleCatalogue && !db.Products.Any())
            await SeedSampleCatalogueAsync(db);
    }

    /// <summary>
    /// Creates the administrator account.
    ///
    /// In Development this is the well-known local login. Anywhere else the operator
    /// must supply <c>Seed:AdminEmail</c> and <c>Seed:AdminPassword</c>; if they do not,
    /// no administrator is created and a warning is logged. That is deliberate -- an
    /// unusable fresh deployment is a far better failure than one with a default
    /// password that is published in this repository's README.
    /// </summary>
    public static async Task SeedAccountsAsync(AppDbContext db, IConfiguration cfg,
        bool isDevelopment, ILogger logger)
    {
        if (await db.Users.AnyAsync(u => u.Role == "Admin"))
            return;

        string? email;
        string? password;

        if (isDevelopment)
        {
            email = cfg["Seed:AdminEmail"] ?? DevAdminEmail;
            password = cfg["Seed:AdminPassword"] ?? DevAdminPassword;
        }
        else
        {
            email = cfg["Seed:AdminEmail"];
            password = cfg["Seed:AdminPassword"];

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning(
                    "No administrator exists and Seed:AdminEmail / Seed:AdminPassword are not configured, " +
                    "so none was created. Set both (for example via the Seed__AdminEmail and " +
                    "Seed__AdminPassword environment variables) and restart to bootstrap an administrator.");
                return;
            }

            if (password is DevAdminPassword or DevDemoPassword)
                throw new InvalidOperationException(
                    "Seed:AdminPassword is set to one of this project's documented development passwords. " +
                    "Choose a password that has not been published in source control.");
        }

        db.Users.Add(new User
        {
            FullName = "Admin User",
            Email = email!.Trim().ToLowerInvariant(),
            PasswordHash = BCrypt.HashPassword(password!),
            Role = "Admin"
        });
        await db.SaveChangesAsync();
        logger.LogInformation("Created the initial administrator account for {Email}.", email);

        if (isDevelopment) await SeedDemoCustomerAsync(db);
    }

    private static async Task SeedDemoCustomerAsync(AppDbContext db)
    {
        if (await db.Users.AnyAsync(u => u.Email == DevDemoEmail)) return;

        db.Users.Add(new User
        {
            FullName = "Demo Customer",
            Email = DevDemoEmail,
            PasswordHash = BCrypt.HashPassword(DevDemoPassword),
            Role = "Customer"
        });
        await db.SaveChangesAsync();
    }

    private static async Task SeedSampleCatalogueAsync(AppDbContext db)
    {
        var juices = await db.Categories.FirstAsync(c => c.Name == "Juices");
        var smoothies = await db.Categories.FirstAsync(c => c.Name == "Smoothies");
        var detox = await db.Categories.FirstAsync(c => c.Name == "Detox Drinks");

        var products = new List<Product>
        {
            NewProduct("Cold-Pressed Orange Juice", "100% fresh oranges, cold-pressed to preserve vitamin C. No added sugar.", 3.49m, 40, juices.Id, "orange-juice", 4.29m),
            NewProduct("Apple & Ginger Juice", "Crisp apples with a spicy ginger kick, great for digestion.", 3.99m, 32, juices.Id, "apple-ginger"),
            NewProduct("Beetroot & Carrot Juice", "Earthy beetroot blended with sweet carrot for a nutrient-dense boost.", 4.29m, 18, juices.Id, "beet-carrot"),
            NewProduct("Pineapple Coconut Juice", "Tropical pineapple with creamy coconut water.", 3.79m, 25, juices.Id, "pineapple-coconut", 4.49m),
            NewProduct("Mango Banana Smoothie", "Sweet mango and banana blended with oat milk.", 4.49m, 30, smoothies.Id, "mango-banana"),
            NewProduct("Berry Blast Smoothie", "Strawberries, blueberries and raspberries with Greek yoghurt.", 4.79m, 22, smoothies.Id, "berry-blast", 5.99m),
            NewProduct("Peanut Butter Protein Smoothie", "Banana, peanut butter and whey protein for post-workout recovery.", 5.29m, 15, smoothies.Id, "pb-protein"),
            NewProduct("Green Detox Cleanse", "Kale, spinach, cucumber, celery and lemon. Our best-selling detox blend.", 4.99m, 20, detox.Id, "green-detox"),
            NewProduct("Charcoal Lemonade Detox", "Activated charcoal, lemon and agave for a gentle daily reset.", 4.59m, 8, detox.Id, "charcoal-lemonade"),
            NewProduct("Turmeric Ginger Shot", "Concentrated anti-inflammatory shot with turmeric, ginger and black pepper.", 2.49m, 60, detox.Id, "turmeric-shot", 2.99m),
        };

        db.Products.AddRange(products);
        await db.SaveChangesAsync();

        var demo = await db.Users.FirstOrDefaultAsync(u => u.Email == DevDemoEmail);
        if (demo != null)
        {
            db.ProductReviews.AddRange(
                new ProductReview { ProductId = products[0].Id, UserId = demo.Id, UserName = demo.FullName, Rating = 5, Comment = "So fresh, tastes like the orange itself!" },
                new ProductReview { ProductId = products[4].Id, UserId = demo.Id, UserName = demo.FullName, Rating = 4, Comment = "Great breakfast smoothie, a little sweet for me." },
                new ProductReview { ProductId = products[7].Id, UserId = demo.Id, UserName = demo.FullName, Rating = 5, Comment = "My go-to detox after a heavy weekend." }
            );
            await db.SaveChangesAsync();
        }
    }

    private static Product NewProduct(string name, string description, decimal price, int stock,
        int categoryId, string imageSeed, decimal? compareAtPrice = null)
    {
        var imageUrl = $"https://picsum.photos/seed/{imageSeed}/600/600";
        return new Product
        {
            Name = name,
            Description = description,
            Price = price,
            CompareAtPrice = compareAtPrice,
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
