namespace RawWorld.API.DTOs;

using System.ComponentModel.DataAnnotations;

public record ProductDto(int Id, string Name, string Description, decimal Price,
                         decimal? CompareAtPrice,
                         int Stock, string? ImageUrl, List<string> ImageUrls,
                         string? Category, int? CategoryId,
                         double? AverageRating, int ReviewCount);

public record CreateProductDto(
    [Required, StringLength(200, MinimumLength = 2)] string Name,
    [Required, StringLength(2000, MinimumLength = 2)] string Description,
    [Range(0.01, 100000)] decimal Price,
    [Range(0.01, 100000)] decimal? CompareAtPrice,
    [Range(0, 1_000_000)] int StockQuantity,
    int? CategoryId,
    [StringLength(2000)] string? ImageUrl,
    [MaxLength(20)] List<string>? ImageUrls);

public record PagedResult<T>(List<T> Items, int TotalCount, int Page, int PageSize);

public record CategoryDto(int Id, string Name, int ProductCount);

public record CreateCategoryDto(
    [Required, StringLength(60, MinimumLength = 2)] string Name);

public record ReviewDto(int Id, int UserId, string UserName, int Rating, string? Comment,
                        DateTime CreatedAt, DateTime? UpdatedAt,
                        bool IsVerifiedPurchase, int HelpfulCount);

public record CreateReviewDto(
    [Range(1, 5)] int Rating,
    [StringLength(1000)] string? Comment);

/// <summary>How many reviews gave each star rating, for the ratings histogram.</summary>
public record RatingBucketDto(int Stars, int Count);

public record ReviewSummaryDto(double? Average, int Total, List<RatingBucketDto> Buckets,
                               List<ReviewDto> Reviews);

/// <summary>A typeahead entry: either a product name or a category.</summary>
public record SearchSuggestionDto(string Text, string Type, int? ProductId, int? CategoryId);
