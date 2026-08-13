namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
using RawWorld.API.Models;

public enum ReviewWriteResult
{
    Ok,
    InvalidRating,
    ProductUnavailable,
    AlreadyReviewed,
    NotFound,
    OwnReview
}

public interface IReviewService
{
    /// <summary>The ratings histogram, the overall average and one page of reviews.</summary>
    Task<ReviewSummaryDto> GetForProductAsync(int productId, int page, int pageSize);

    Task<ReviewWriteResult> AddAsync(int userId, int productId, CreateReviewDto dto);

    /// <summary>Edits a review the caller owns; any other review is reported as missing.</summary>
    Task<ReviewWriteResult> UpdateAsync(int userId, int productId, int reviewId, CreateReviewDto dto);

    Task<ReviewWriteResult> DeleteAsync(int userId, int productId, int reviewId, bool isAdmin);

    /// <summary>Records one helpful vote per user; repeat votes succeed without counting again.</summary>
    Task<ReviewWriteResult> MarkHelpfulAsync(int userId, int productId, int reviewId);
}

public class ReviewService(AppDbContext db) : IReviewService
{
    private const int MinRating = 1;
    private const int MaxRating = 5;

    public async Task<ReviewSummaryDto> GetForProductAsync(int productId, int page, int pageSize)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 20 : pageSize;

        var q = db.ProductReviews.Where(r => r.ProductId == productId);

        var counts = await q
            .GroupBy(r => r.Rating)
            .Select(g => new { Stars = g.Key, Count = g.Count() })
            .ToListAsync();

        var total = counts.Sum(c => c.Count);
        double? average = total == 0
            ? null
            : counts.Sum(c => (double)c.Stars * c.Count) / total;

        // Every star value is present even at zero, so the histogram has a fixed
        // shape the client can render without filling gaps itself.
        var buckets = Enumerable.Range(MinRating, MaxRating - MinRating + 1)
            .Reverse()
            .Select(stars => new RatingBucketDto(
                stars, counts.FirstOrDefault(c => c.Stars == stars)?.Count ?? 0))
            .ToList();

        var reviews = await q
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new ReviewDto(r.Id, r.UserId, r.UserName, r.Rating, r.Comment,
                r.CreatedAt, r.UpdatedAt, r.IsVerifiedPurchase, r.HelpfulCount))
            .ToListAsync();

        return new ReviewSummaryDto(average, total, buckets, reviews);
    }

    public async Task<ReviewWriteResult> AddAsync(int userId, int productId, CreateReviewDto dto)
    {
        if (dto.Rating is < MinRating or > MaxRating) return ReviewWriteResult.InvalidRating;

        // A soft-deleted or unknown product must not gain reviews; the second case
        // would otherwise surface as a foreign-key violation -> HTTP 500.
        if (!await db.Products.AnyAsync(p => p.Id == productId && p.IsActive))
            return ReviewWriteResult.ProductUnavailable;

        // The display name comes from the users table rather than the token's name
        // claim: the claim is fixed at sign-in and goes stale when the user renames.
        var userName = await db.Users
            .Where(u => u.Id == userId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync();
        if (userName == null) return ReviewWriteResult.NotFound;

        if (await db.ProductReviews.AnyAsync(r => r.ProductId == productId && r.UserId == userId))
            return ReviewWriteResult.AlreadyReviewed;

        var verified = await db.OrderItems.AnyAsync(i =>
            i.ProductId == productId &&
            i.Order!.UserId == userId &&
            i.Order.Status != "Cancelled");

        var review = new ProductReview
        {
            ProductId = productId,
            UserId = userId,
            UserName = userName,
            Rating = dto.Rating,
            Comment = dto.Comment,
            IsVerifiedPurchase = verified
        };
        db.ProductReviews.Add(review);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two concurrent posts raced past the check above; the unique index on
            // (UserId, ProductId) is the real guard, this just makes the loser fail cleanly.
            db.Entry(review).State = EntityState.Detached;
            return ReviewWriteResult.AlreadyReviewed;
        }
        return ReviewWriteResult.Ok;
    }

    public async Task<ReviewWriteResult> UpdateAsync(int userId, int productId, int reviewId, CreateReviewDto dto)
    {
        if (dto.Rating is < MinRating or > MaxRating) return ReviewWriteResult.InvalidRating;

        // Ownership is part of the lookup, so someone else's review is simply not
        // found rather than being fetched and then refused.
        var review = await db.ProductReviews
            .FirstOrDefaultAsync(r => r.Id == reviewId && r.ProductId == productId && r.UserId == userId);
        if (review == null) return ReviewWriteResult.NotFound;

        review.Rating = dto.Rating;
        review.Comment = dto.Comment;
        review.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return ReviewWriteResult.Ok;
    }

    public async Task<ReviewWriteResult> DeleteAsync(int userId, int productId, int reviewId, bool isAdmin)
    {
        var review = await db.ProductReviews
            .Where(r => r.Id == reviewId && r.ProductId == productId)
            .Where(r => isAdmin || r.UserId == userId)
            .FirstOrDefaultAsync();
        if (review == null) return ReviewWriteResult.NotFound;

        // Votes carry no foreign key for the database to cascade from, so they are
        // cleared here instead of being left orphaned.
        db.ReviewHelpfulVotes.RemoveRange(db.ReviewHelpfulVotes.Where(v => v.ReviewId == reviewId));
        db.ProductReviews.Remove(review);
        await db.SaveChangesAsync();
        return ReviewWriteResult.Ok;
    }

    public async Task<ReviewWriteResult> MarkHelpfulAsync(int userId, int productId, int reviewId)
    {
        var authorId = await db.ProductReviews
            .Where(r => r.Id == reviewId && r.ProductId == productId)
            .Select(r => (int?)r.UserId)
            .FirstOrDefaultAsync();
        if (authorId == null) return ReviewWriteResult.NotFound;
        if (authorId == userId) return ReviewWriteResult.OwnReview;

        if (await db.ReviewHelpfulVotes.AnyAsync(v => v.ReviewId == reviewId && v.UserId == userId))
            return ReviewWriteResult.Ok;

        var vote = new ReviewHelpfulVote { ReviewId = reviewId, UserId = userId };
        db.ReviewHelpfulVotes.Add(vote);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Lost the race against the unique index on (ReviewId, UserId): the vote
            // already exists, so drop this one rather than counting it twice.
            db.Entry(vote).State = EntityState.Detached;
            return ReviewWriteResult.Ok;
        }

        // Incremented in the database rather than on a loaded entity so simultaneous
        // votes cannot overwrite one another with the same stale count.
        await db.ProductReviews
            .Where(r => r.Id == reviewId)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.HelpfulCount, r => r.HelpfulCount + 1));
        return ReviewWriteResult.Ok;
    }
}
