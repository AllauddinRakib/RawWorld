namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
using RawWorld.API.Models;

public interface IProductService
{
    Task<PagedResult<ProductDto>> GetAllAsync(ProductQuery query);
    Task<ProductDto?> GetByIdAsync(int id);
    Task<ProductDto> CreateAsync(CreateProductDto dto);
    Task<bool> UpdateAsync(int id, CreateProductDto dto);
    Task<bool> DeleteAsync(int id);

    Task<List<ProductDto>> GetDealsAsync(int take);
    Task<List<ProductDto>> GetRelatedAsync(int productId, int take);
    Task<List<SearchSuggestionDto>> GetSuggestionsAsync(string term, int take);

    Task RecordViewAsync(int userId, int productId);
    Task<List<ProductDto>> GetRecentlyViewedAsync(int userId, int take);
}

/// <summary>Filters for the catalogue listing. Grouped into one record so the signature stays readable.</summary>
public record ProductQuery(string? Search = null, int? CategoryId = null, decimal? MinPrice = null,
                           decimal? MaxPrice = null, double? MinRating = null, bool OnlyDeals = false,
                           bool InStockOnly = false, string? Sort = null, int Page = 1, int PageSize = 20);

public class ProductService(AppDbContext db) : IProductService
{
    private const int MaxPageSize = 100;

    public async Task<PagedResult<ProductDto>> GetAllAsync(ProductQuery query)
    {
        var page = query.Page < 1 ? 1 : query.Page;
        var pageSize = query.PageSize is < 1 or > MaxPageSize ? 20 : query.PageSize;

        var q = db.Products.Include(p => p.Category).Include(p => p.Images).Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(p => p.Name.Contains(term) || p.Description.Contains(term));
        }
        if (query.CategoryId.HasValue) q = q.Where(p => p.CategoryId == query.CategoryId);
        if (query.MinPrice.HasValue) q = q.Where(p => p.Price >= query.MinPrice);
        if (query.MaxPrice.HasValue) q = q.Where(p => p.Price <= query.MaxPrice);
        if (query.InStockOnly) q = q.Where(p => p.StockQuantity > 0);
        if (query.OnlyDeals) q = q.Where(p => p.CompareAtPrice != null && p.CompareAtPrice > p.Price);

        // Rating is an aggregate over another table, so it is applied as a subquery
        // filter rather than against a column.
        if (query.MinRating is double minRating)
            q = q.Where(p => db.ProductReviews.Where(r => r.ProductId == p.Id)
                               .Average(r => (double?)r.Rating) >= minRating);

        q = query.Sort switch
        {
            "price_asc" => q.OrderBy(p => p.Price),
            "price_desc" => q.OrderByDescending(p => p.Price),
            "name" => q.OrderBy(p => p.Name),
            "rating" => q.OrderByDescending(p =>
                db.ProductReviews.Where(r => r.ProductId == p.Id).Average(r => (double?)r.Rating) ?? 0),
            "discount" => q.OrderByDescending(p =>
                p.CompareAtPrice == null ? 0 : (p.CompareAtPrice.Value - p.Price) / p.CompareAtPrice.Value),
            _ => q.OrderByDescending(p => p.CreatedAt)
        };

        var totalCount = await q.CountAsync();
        var products = await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        var items = await ToDtosAsync(products);
        return new PagedResult<ProductDto>(items, totalCount, page, pageSize);
    }

    public async Task<ProductDto?> GetByIdAsync(int id)
    {
        var p = await db.Products.Include(p => p.Category).Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (p == null) return null;
        return (await ToDtosAsync([p]))[0];
    }

    public async Task<List<ProductDto>> GetDealsAsync(int take)
    {
        var products = await db.Products.Include(p => p.Category).Include(p => p.Images)
            .Where(p => p.IsActive && p.CompareAtPrice != null && p.CompareAtPrice > p.Price)
            .OrderByDescending(p => (p.CompareAtPrice!.Value - p.Price) / p.CompareAtPrice.Value)
            .Take(Clamp(take))
            .ToListAsync();
        return await ToDtosAsync(products);
    }

    /// <summary>Other products in the same category, used for the "you may also like" rail.</summary>
    public async Task<List<ProductDto>> GetRelatedAsync(int productId, int take)
    {
        var categoryId = await db.Products.Where(p => p.Id == productId)
            .Select(p => p.CategoryId).FirstOrDefaultAsync();

        var q = db.Products.Include(p => p.Category).Include(p => p.Images)
            .Where(p => p.IsActive && p.Id != productId);

        q = categoryId.HasValue ? q.Where(p => p.CategoryId == categoryId) : q;

        var products = await q.OrderByDescending(p => p.CreatedAt).Take(Clamp(take)).ToListAsync();
        return await ToDtosAsync(products);
    }

    public async Task<List<SearchSuggestionDto>> GetSuggestionsAsync(string term, int take)
    {
        term = term.Trim();
        if (term.Length < 2) return [];

        var limit = Clamp(take);

        var products = await db.Products
            .Where(p => p.IsActive && p.Name.Contains(term))
            .OrderBy(p => p.Name)
            .Take(limit)
            .Select(p => new SearchSuggestionDto(p.Name, "Product", p.Id, null))
            .ToListAsync();

        var categories = await db.Categories
            .Where(c => c.Name.Contains(term))
            .OrderBy(c => c.Name)
            .Take(limit)
            .Select(c => new SearchSuggestionDto(c.Name, "Category", null, c.Id))
            .ToListAsync();

        return [.. categories, .. products];
    }

    /// <summary>
    /// Upserts the user's view record. One row per user/product (there is a unique
    /// index), so re-viewing refreshes the timestamp instead of growing the table.
    /// </summary>
    public async Task RecordViewAsync(int userId, int productId)
    {
        if (!await db.Products.AnyAsync(p => p.Id == productId && p.IsActive)) return;

        var existing = await db.RecentlyViewedProducts
            .FirstOrDefaultAsync(v => v.UserId == userId && v.ProductId == productId);

        if (existing != null) existing.ViewedAt = DateTime.UtcNow;
        else db.RecentlyViewedProducts.Add(new RecentlyViewedProduct { UserId = userId, ProductId = productId });

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two views of the same product raced the insert; the unique index kept the
            // table correct and browsing history is not worth failing a request over.
        }
    }

    public async Task<List<ProductDto>> GetRecentlyViewedAsync(int userId, int take)
    {
        var products = await db.RecentlyViewedProducts
            .Where(v => v.UserId == userId && v.Product!.IsActive)
            .OrderByDescending(v => v.ViewedAt)
            .Take(Clamp(take))
            .Select(v => v.Product!)
            .Include(p => p.Category)
            .Include(p => p.Images)
            .ToListAsync();

        return await ToDtosAsync(products);
    }

    public async Task<ProductDto> CreateAsync(CreateProductDto dto)
    {
        var p = new Product
        {
            Name = dto.Name,
            Description = dto.Description,
            Price = dto.Price,
            CompareAtPrice = dto.CompareAtPrice,
            StockQuantity = dto.StockQuantity,
            CategoryId = dto.CategoryId,
            ImageUrl = SafeImageUrl(dto.ImageUrl)
        };
        AssignImages(p, dto.ImageUrls);
        db.Products.Add(p);
        await db.SaveChangesAsync();
        if (p.CategoryId.HasValue)
            await db.Entry(p).Reference(x => x.Category).LoadAsync();
        return (await ToDtosAsync([p]))[0];
    }

    public async Task<bool> UpdateAsync(int id, CreateProductDto dto)
    {
        var p = await db.Products.Include(p => p.Images).FirstOrDefaultAsync(p => p.Id == id);
        if (p == null) return false;
        p.Name = dto.Name; p.Description = dto.Description;
        p.Price = dto.Price; p.CompareAtPrice = dto.CompareAtPrice;
        p.StockQuantity = dto.StockQuantity;
        p.CategoryId = dto.CategoryId; p.ImageUrl = SafeImageUrl(dto.ImageUrl);
        if (dto.ImageUrls != null)
        {
            db.ProductImages.RemoveRange(p.Images);
            p.Images.Clear();
            AssignImages(p, dto.ImageUrls);
        }
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var p = await db.Products.FindAsync(id);
        if (p == null) return false;
        p.IsActive = false;
        await db.SaveChangesAsync();
        return true;
    }

    private static int Clamp(int take) => take is < 1 or > MaxPageSize ? 10 : take;

    /// <summary>
    /// Only http(s) image URLs are stored. Without this, `javascript:` and `data:`
    /// URIs are persistable and become stored XSS the moment anything renders the
    /// catalogue in a browser.
    /// </summary>
    private static string? SafeImageUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? url
            : null;
    }

    private static void AssignImages(Product p, List<string>? urls)
    {
        if (urls == null) return;
        int order = 0;
        foreach (var url in urls.Select(SafeImageUrl).Where(u => u != null))
            p.Images.Add(new ProductImage { ImageUrl = url!, SortOrder = order++ });
    }

    private async Task<List<ProductDto>> ToDtosAsync(List<Product> products)
    {
        var ids = products.Select(p => p.Id).ToList();
        var ratings = await db.ProductReviews
            .Where(r => ids.Contains(r.ProductId))
            .GroupBy(r => r.ProductId)
            .Select(g => new { ProductId = g.Key, Avg = g.Average(r => (double)r.Rating), Count = g.Count() })
            .ToListAsync();

        return products.Select(p =>
        {
            var rating = ratings.FirstOrDefault(r => r.ProductId == p.Id);
            var imageUrls = p.Images.OrderBy(i => i.SortOrder).Select(i => i.ImageUrl).ToList();
            return new ProductDto(p.Id, p.Name, p.Description, p.Price, p.CompareAtPrice,
                p.StockQuantity, p.ImageUrl, imageUrls, p.Category?.Name, p.CategoryId,
                rating?.Avg, rating?.Count ?? 0);
        }).ToList();
    }
}
