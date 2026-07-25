namespace RawWorld.API.DTOs;

using System.ComponentModel.DataAnnotations;

public record ProductDto(int Id, string Name, string Description, decimal Price,
                         int Stock, string? ImageUrl, List<string> ImageUrls,
                         string? Category, int? CategoryId,
                         double? AverageRating, int ReviewCount);

public record CreateProductDto(
    [Required, StringLength(200, MinimumLength = 2)] string Name,
    [Required, StringLength(2000, MinimumLength = 2)] string Description,
    [Range(0.01, 100000)] decimal Price,
    [Range(0, 1_000_000)] int StockQuantity,
    int? CategoryId,
    [StringLength(2000)] string? ImageUrl,
    [MaxLength(20)] List<string>? ImageUrls);

public record PagedResult<T>(List<T> Items, int TotalCount, int Page, int PageSize);

public record CategoryDto(int Id, string Name, int ProductCount);

public record CreateCategoryDto(
    [Required, StringLength(60, MinimumLength = 2)] string Name);

public record ReviewDto(int Id, string UserName, int Rating, string? Comment, DateTime CreatedAt);

public record CreateReviewDto(
    [Range(1, 5)] int Rating,
    [StringLength(1000)] string? Comment);
