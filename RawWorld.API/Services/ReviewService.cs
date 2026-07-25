namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
using RawWorld.API.Models;

public interface IReviewService
{
    Task<List<ReviewDto>> GetForProductAsync(int productId);
    Task<(bool success, string? error)> AddReviewAsync(int userId, string userName, int productId, CreateReviewDto dto);
}

public class ReviewService(AppDbContext db) : IReviewService
{
    public async Task<List<ReviewDto>> GetForProductAsync(int productId) =>
        await db.ProductReviews.Where(r => r.ProductId == productId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new ReviewDto(r.Id, r.UserName, r.Rating, r.Comment, r.CreatedAt))
            .ToListAsync();

    public async Task<(bool success, string? error)> AddReviewAsync(int userId, string userName, int productId, CreateReviewDto dto)
    {
        if (dto.Rating < 1 || dto.Rating > 5) return (false, "Rating must be between 1 and 5");

        var productExists = await db.Products.AnyAsync(p => p.Id == productId && p.IsActive);
        if (!productExists) return (false, "Product not found");

        var alreadyReviewed = await db.ProductReviews.AnyAsync(r => r.ProductId == productId && r.UserId == userId);
        if (alreadyReviewed) return (false, "You have already reviewed this product");

        db.ProductReviews.Add(new ProductReview
        {
            ProductId = productId,
            UserId = userId,
            UserName = userName,
            Rating = dto.Rating,
            Comment = dto.Comment
        });
        await db.SaveChangesAsync();
        return (true, null);
    }
}
