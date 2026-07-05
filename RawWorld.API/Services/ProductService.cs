namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
using RawWorld.API.Models;

public interface IProductService
{
    Task<PagedResult<ProductDto>> GetAllAsync(string? search, int? categoryId, decimal? minPrice,
        decimal? maxPrice, string? sort, int page, int pageSize);
    Task<ProductDto?> GetByIdAsync(int id);
    Task<ProductDto> CreateAsync(CreateProductDto dto);
    Task<bool> UpdateAsync(int id, CreateProductDto dto);
    Task<bool> DeleteAsync(int id);
}

public class ProductService(AppDbContext db) : IProductService
{
    public async Task<PagedResult<ProductDto>> GetAllAsync(string? search, int? categoryId,
        decimal? minPrice, decimal? maxPrice, string? sort, int page, int pageSize)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 20 : pageSize;

        var q = db.Products.Include(p => p.Category).Include(p => p.Images).Where(p => p.IsActive);

        if (!string.IsNullOrWhiteSpace(search))
            q = q.Where(p => p.Name.Contains(search) || p.Description.Contains(search));
        if (categoryId.HasValue)
            q = q.Where(p => p.CategoryId == categoryId);
        if (minPrice.HasValue)
            q = q.Where(p => p.Price >= minPrice);
        if (maxPrice.HasValue)
            q = q.Where(p => p.Price <= maxPrice);

        q = sort switch
        {
            "price_asc" => q.OrderBy(p => p.Price),
            "price_desc" => q.OrderByDescending(p => p.Price),
            "name" => q.OrderBy(p => p.Name),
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

    public async Task<ProductDto> CreateAsync(CreateProductDto dto)
    {
        var p = new Product
        {
            Name = dto.Name,
            Description = dto.Description,
            Price = dto.Price,
            StockQuantity = dto.StockQuantity,
            CategoryId = dto.CategoryId,
            ImageUrl = dto.ImageUrl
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
        p.Price = dto.Price; p.StockQuantity = dto.StockQuantity;
        p.CategoryId = dto.CategoryId; p.ImageUrl = dto.ImageUrl;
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

    private static void AssignImages(Product p, List<string>? urls)
    {
        if (urls == null) return;
        int order = 0;
        foreach (var url in urls.Where(u => !string.IsNullOrWhiteSpace(u)))
            p.Images.Add(new ProductImage { ImageUrl = url, SortOrder = order++ });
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
            return new ProductDto(p.Id, p.Name, p.Description, p.Price, p.StockQuantity,
                p.ImageUrl, imageUrls, p.Category?.Name, p.CategoryId,
                rating?.Avg, rating?.Count ?? 0);
        }).ToList();
    }
}
