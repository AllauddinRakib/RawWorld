namespace RawWorld.API.DTOs;

public record ProductDto(int Id, string Name, string Description, decimal Price,
                         int Stock, string? ImageUrl, List<string> ImageUrls,
                         string? Category, int? CategoryId,
                         double? AverageRating, int ReviewCount);

public record CreateProductDto(string Name, string Description, decimal Price,
                               int StockQuantity, int? CategoryId, string? ImageUrl,
                               List<string>? ImageUrls);

public record PagedResult<T>(List<T> Items, int TotalCount, int Page, int PageSize);

public record CategoryDto(int Id, string Name, int ProductCount);
public record CreateCategoryDto(string Name);

public record ReviewDto(int Id, string UserName, int Rating, string? Comment, DateTime CreatedAt);
public record CreateReviewDto(int Rating, string? Comment);
