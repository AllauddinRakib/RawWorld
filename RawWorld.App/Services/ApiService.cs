namespace RawWorld.App.Services;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using RawWorld.App.Models;

public class ApiService
{
    private readonly HttpClient _http;

#if DEBUG
    // Local dev only: 10.0.2.2 is the Android emulator's alias for the host
    // machine's localhost, where `dotnet run` serves the API over HTTPS with a
    // self-signed dev certificate.
    private const string Base = "https://10.0.2.2:7055";
#else
    // Production: point this at the deployed API's real, publicly trusted
    // HTTPS endpoint before shipping a Release build.
    private const string Base = "https://api.rawworld.example.com";
#endif

    public ApiService()
    {
        var handler = new HttpClientHandler();
#if DEBUG
        // Trusts only the local emulator's self-signed dev certificate. This must
        // never apply to a Release build talking to a real backend -- doing so
        // would accept ANY certificate and defeat TLS entirely (MITM risk).
        handler.ServerCertificateCustomValidationCallback =
            (message, cert, chain, errors) => true;
#endif
        _http = new HttpClient(handler) { BaseAddress = new Uri(Base) };
    }

    public void SetToken(string token) =>
        _http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);

    public Task<AuthResponse?> RegisterAsync(RegisterRequest r) =>
        PostJson<AuthResponse>("/api/auth/register", r);

    public Task<AuthResponse?> LoginAsync(string email, string pass) =>
        PostJson<AuthResponse>("/api/auth/login", new { email, password = pass });

    public Task<AuthResponse?> RefreshAsync(string rt) =>
        PostJson<AuthResponse>("/api/auth/refresh", new { refreshToken = rt });

    public Task<PagedResult<ProductModel>?> GetProductsAsync(string? search = null, int? categoryId = null,
        decimal? minPrice = null, decimal? maxPrice = null, string? sort = null, int page = 1, int pageSize = 50)
    {
        var parts = new List<string> { $"page={page}", $"pageSize={pageSize}" };
        if (!string.IsNullOrWhiteSpace(search)) parts.Add($"search={Uri.EscapeDataString(search)}");
        if (categoryId.HasValue) parts.Add($"categoryId={categoryId.Value}");
        if (minPrice.HasValue) parts.Add($"minPrice={minPrice.Value}");
        if (maxPrice.HasValue) parts.Add($"maxPrice={maxPrice.Value}");
        if (!string.IsNullOrWhiteSpace(sort)) parts.Add($"sort={Uri.EscapeDataString(sort)}");
        return _http.GetFromJsonAsync<PagedResult<ProductModel>>($"/api/products?{string.Join('&', parts)}");
    }

    public Task<ProductModel?> GetProductAsync(int id) =>
        _http.GetFromJsonAsync<ProductModel>($"/api/products/{id}");

    public Task<List<CategoryModel>?> GetCategoriesAsync() =>
        _http.GetFromJsonAsync<List<CategoryModel>>("/api/categories");

    public Task<List<ReviewModel>?> GetReviewsAsync(int productId) =>
        _http.GetFromJsonAsync<List<ReviewModel>>($"/api/products/{productId}/reviews");

    public async Task<bool> AddReviewAsync(int productId, int rating, string? comment)
    {
        var res = await _http.PostAsJsonAsync($"/api/products/{productId}/reviews", new { rating, comment });
        return res.IsSuccessStatusCode;
    }

    public Task<List<ProductModel>?> GetWishlistAsync() =>
        _http.GetFromJsonAsync<List<ProductModel>>("/api/wishlist");

    public Task AddToWishlistAsync(int productId) =>
        _http.PostAsync($"/api/wishlist/{productId}", null);

    public Task RemoveFromWishlistAsync(int productId) =>
        _http.DeleteAsync($"/api/wishlist/{productId}");

    public Task<List<CartItemModel>?> GetCartAsync() =>
        _http.GetFromJsonAsync<List<CartItemModel>>("/api/cart");

    public Task AddToCartAsync(int productId, int qty = 1) =>
        _http.PostAsync($"/api/cart/{productId}?qty={qty}", null);

    public Task RemoveFromCartAsync(int productId) =>
        _http.DeleteAsync($"/api/cart/{productId}");

    public Task<CouponValidationModel?> ValidateCouponAsync(string code, decimal subtotal) =>
        PostJson<CouponValidationModel>("/api/coupons/validate", new { code, subtotal });

    public Task<OrderModel?> PlaceOrderAsync(string address, string? couponCode) =>
        PostJson<OrderModel>("/api/orders", new { address, couponCode });

    public Task<List<OrderModel>?> GetMyOrdersAsync() =>
        _http.GetFromJsonAsync<List<OrderModel>>("/api/orders");

    public Task<OrderModel?> GetOrderAsync(int id) =>
        _http.GetFromJsonAsync<OrderModel>($"/api/orders/{id}");

    public async Task<bool> CancelOrderAsync(int id)
    {
        var res = await _http.PostAsync($"/api/orders/{id}/cancel", null);
        return res.IsSuccessStatusCode;
    }

    public Task<List<OrderModel>?> GetAllOrdersAsync() =>
        _http.GetFromJsonAsync<List<OrderModel>>("/api/admin/orders");

    public Task UpdateOrderStatusAsync(int id, string status) =>
        _http.PutAsync($"/api/admin/orders/{id}/status?status={status}", null);

    public Task<AdminDashboardModel?> GetAdminDashboardAsync() =>
        _http.GetFromJsonAsync<AdminDashboardModel>("/api/admin/dashboard");

    private async Task<T?> PostJson<T>(string url, object body)
    {
        var res = await _http.PostAsJsonAsync(url, body);
        return res.IsSuccessStatusCode
            ? await res.Content.ReadFromJsonAsync<T>()
            : default;
    }

    public async Task<ProductModel?> CreateProductAsync(string name, string description,
        decimal price, int stock, int? categoryId, List<string>? imageUrls)
    {
        var body = new
        {
            name,
            description,
            price,
            stockQuantity = stock,
            categoryId,
            imageUrl = imageUrls?.FirstOrDefault() ?? "",
            imageUrls
        };
        return await PostJson<ProductModel>("/api/products", body);
    }

    public async Task<bool> UpdateProductAsync(int id, string name, string description,
        decimal price, int stock, int? categoryId, List<string>? imageUrls)
    {
        var body = new
        {
            name,
            description,
            price,
            stockQuantity = stock,
            categoryId,
            imageUrl = imageUrls?.FirstOrDefault() ?? "",
            imageUrls
        };
        var res = await _http.PutAsJsonAsync($"/api/products/{id}", body);
        return res.IsSuccessStatusCode;
    }

    public async Task<bool> DeleteProductAsync(int id)
    {
        var res = await _http.DeleteAsync($"/api/products/{id}");
        return res.IsSuccessStatusCode;
    }

    public async Task<bool> CreateCategoryAsync(string name)
    {
        var res = await _http.PostAsJsonAsync("/api/categories", new { name });
        return res.IsSuccessStatusCode;
    }

    public async Task<bool> DeleteCategoryAsync(int id)
    {
        var res = await _http.DeleteAsync($"/api/categories/{id}");
        return res.IsSuccessStatusCode;
    }
}
