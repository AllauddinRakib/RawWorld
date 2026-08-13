namespace RawWorld.App.Services;

using System.Net.Http.Json;
using System.Text.Json;
using RawWorld.App.Models;

/// <summary>
/// Thin typed wrapper over the REST API.
///
/// The bearer token is no longer set here: <see cref="AuthTokenHandler"/> attaches it
/// per request and renews it on 401, so a token refreshed on one screen is immediately
/// in effect everywhere.
/// </summary>
public class ApiService(HttpClient http)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // ---- Auth ------------------------------------------------------------------

    public Task<AuthResponse?> RegisterAsync(RegisterRequest r) =>
        PostAsync<AuthResponse>("/api/auth/register", r);

    public Task<AuthResponse?> LoginAsync(string email, string pass) =>
        PostAsync<AuthResponse>("/api/auth/login", new { email, password = pass });

    public Task<bool> LogoutAsync(string refreshToken) =>
        SendAsync(HttpMethod.Post, "/api/auth/logout", new { refreshToken });

    public Task<(bool ok, string? error)> ChangePasswordAsync(string currentPassword, string newPassword) =>
        SendWithErrorAsync(HttpMethod.Post, "/api/auth/change-password",
            new { currentPassword, newPassword });

    // ---- Catalogue -------------------------------------------------------------

    public Task<PagedResult<ProductModel>?> GetProductsAsync(string? search = null, int? categoryId = null,
        decimal? minPrice = null, decimal? maxPrice = null, double? minRating = null,
        bool onlyDeals = false, bool inStockOnly = false, string? sort = null,
        int page = 1, int pageSize = 20)
    {
        var q = new QueryBuilder()
            .Add("page", page)
            .Add("pageSize", pageSize)
            .Add("search", search)
            .Add("categoryId", categoryId)
            .Add("minPrice", minPrice)
            .Add("maxPrice", maxPrice)
            .Add("minRating", minRating)
            .Add("sort", sort);

        if (onlyDeals) q.Add("onlyDeals", true);
        if (inStockOnly) q.Add("inStockOnly", true);

        return GetAsync<PagedResult<ProductModel>>($"/api/products{q}");
    }

    public Task<ProductModel?> GetProductAsync(int id) =>
        GetAsync<ProductModel>($"/api/products/{id}");

    public Task<List<ProductModel>?> GetDealsAsync(int take = 10) =>
        GetAsync<List<ProductModel>>($"/api/products/deals?take={take}");

    public Task<List<ProductModel>?> GetRelatedAsync(int productId, int take = 8) =>
        GetAsync<List<ProductModel>>($"/api/products/{productId}/related?take={take}");

    public Task<List<ProductModel>?> GetRecentlyViewedAsync(int take = 10) =>
        GetAsync<List<ProductModel>>($"/api/products/recently-viewed?take={take}");

    public Task<List<SearchSuggestionModel>?> GetSuggestionsAsync(string term, int take = 8) =>
        GetAsync<List<SearchSuggestionModel>>(
            $"/api/products/suggestions?term={Uri.EscapeDataString(term)}&take={take}");

    public Task<List<CategoryModel>?> GetCategoriesAsync() =>
        GetAsync<List<CategoryModel>>("/api/categories");

    // ---- Reviews ---------------------------------------------------------------

    public Task<ReviewSummaryModel?> GetReviewsAsync(int productId, int page = 1, int pageSize = 20) =>
        GetAsync<ReviewSummaryModel>($"/api/products/{productId}/reviews?page={page}&pageSize={pageSize}");

    public Task<(bool ok, string? error)> AddReviewAsync(int productId, int rating, string? comment) =>
        SendWithErrorAsync(HttpMethod.Post, $"/api/products/{productId}/reviews",
            new { rating, comment });

    public Task<(bool ok, string? error)> UpdateReviewAsync(int productId, int reviewId, int rating, string? comment) =>
        SendWithErrorAsync(HttpMethod.Put, $"/api/products/{productId}/reviews/{reviewId}",
            new { rating, comment });

    public Task<bool> DeleteReviewAsync(int productId, int reviewId) =>
        SendAsync(HttpMethod.Delete, $"/api/products/{productId}/reviews/{reviewId}");

    public Task<bool> MarkReviewHelpfulAsync(int productId, int reviewId) =>
        SendAsync(HttpMethod.Post, $"/api/products/{productId}/reviews/{reviewId}/helpful");

    // ---- Wishlist --------------------------------------------------------------

    public Task<List<ProductModel>?> GetWishlistAsync() =>
        GetAsync<List<ProductModel>>("/api/wishlist");

    public Task<bool> AddToWishlistAsync(int productId) =>
        SendAsync(HttpMethod.Post, $"/api/wishlist/{productId}");

    public Task<bool> RemoveFromWishlistAsync(int productId) =>
        SendAsync(HttpMethod.Delete, $"/api/wishlist/{productId}");

    // ---- Cart ------------------------------------------------------------------

    public Task<List<CartItemModel>?> GetCartAsync() =>
        GetAsync<List<CartItemModel>>("/api/cart");

    /// <summary>Adds units on top of what is already in the cart.</summary>
    public Task<(bool ok, string? error)> AddToCartAsync(int productId, int qty = 1) =>
        SendWithErrorAsync(HttpMethod.Post, $"/api/cart/{productId}?qty={qty}");

    /// <summary>Sets the line to an exact quantity.</summary>
    public Task<(bool ok, string? error)> SetCartQuantityAsync(int productId, int qty) =>
        SendWithErrorAsync(HttpMethod.Put, $"/api/cart/{productId}?qty={qty}");

    public Task<bool> RemoveFromCartAsync(int productId) =>
        SendAsync(HttpMethod.Delete, $"/api/cart/{productId}");

    public Task<List<SavedCartItemModel>?> GetSavedItemsAsync() =>
        GetAsync<List<SavedCartItemModel>>("/api/cart/saved");

    public Task<bool> SaveForLaterAsync(int productId) =>
        SendAsync(HttpMethod.Post, $"/api/cart/{productId}/save-for-later");

    public Task<(bool ok, string? error)> MoveToCartAsync(int productId) =>
        SendWithErrorAsync(HttpMethod.Post, $"/api/cart/saved/{productId}/move-to-cart");

    public Task<bool> RemoveSavedAsync(int productId) =>
        SendAsync(HttpMethod.Delete, $"/api/cart/saved/{productId}");

    // ---- Coupons ---------------------------------------------------------------

    public Task<CouponValidationModel?> ValidateCouponAsync(string code, decimal subtotal) =>
        PostAsync<CouponValidationModel>("/api/coupons/validate", new { code, subtotal });

    // ---- Orders ----------------------------------------------------------------

    public Task<(OrderModel? order, string? error)> PlaceOrderAsync(
        string? address, int? addressId, string? couponCode) =>
        PostWithErrorAsync<OrderModel>("/api/orders", new { address, addressId, couponCode });

    public Task<List<OrderModel>?> GetMyOrdersAsync() =>
        GetAsync<List<OrderModel>>("/api/orders");

    public Task<OrderModel?> GetOrderAsync(int id) =>
        GetAsync<OrderModel>($"/api/orders/{id}");

    public Task<(bool ok, string? error)> CancelOrderAsync(int id) =>
        SendWithErrorAsync(HttpMethod.Post, $"/api/orders/{id}/cancel");

    public Task<ReorderResultModel?> ReorderAsync(int id) =>
        PostAsync<ReorderResultModel>($"/api/orders/{id}/reorder", new { });

    // ---- Addresses -------------------------------------------------------------

    public Task<List<AddressModel>?> GetAddressesAsync() =>
        GetAsync<List<AddressModel>>("/api/addresses");

    public Task<(bool ok, string? error)> CreateAddressAsync(object body) =>
        SendWithErrorAsync(HttpMethod.Post, "/api/addresses", body);

    public Task<(bool ok, string? error)> UpdateAddressAsync(int id, object body) =>
        SendWithErrorAsync(HttpMethod.Put, $"/api/addresses/{id}", body);

    public Task<bool> DeleteAddressAsync(int id) =>
        SendAsync(HttpMethod.Delete, $"/api/addresses/{id}");

    public Task<bool> SetDefaultAddressAsync(int id) =>
        SendAsync(HttpMethod.Post, $"/api/addresses/{id}/default");

    // ---- Profile ---------------------------------------------------------------

    public Task<ProfileModel?> GetProfileAsync() => GetAsync<ProfileModel>("/api/profile");

    public Task<(bool ok, string? error)> UpdateProfileAsync(string fullName, string? phoneNumber) =>
        SendWithErrorAsync(HttpMethod.Put, "/api/profile", new { fullName, phoneNumber });

    // ---- Notifications ---------------------------------------------------------

    public Task<PagedResult<NotificationModel>?> GetNotificationsAsync(
        bool unreadOnly = false, int page = 1, int pageSize = 30) =>
        GetAsync<PagedResult<NotificationModel>>(
            $"/api/notifications?unreadOnly={unreadOnly}&page={page}&pageSize={pageSize}");

    public async Task<int> GetUnreadNotificationCountAsync()
    {
        var result = await GetAsync<UnreadCount>("/api/notifications/unread-count");
        return result?.Count ?? 0;
    }

    public Task<bool> MarkNotificationReadAsync(int id) =>
        SendAsync(HttpMethod.Post, $"/api/notifications/{id}/read");

    public Task<bool> MarkAllNotificationsReadAsync() =>
        SendAsync(HttpMethod.Post, "/api/notifications/read-all");

    public Task<bool> DeleteNotificationAsync(int id) =>
        SendAsync(HttpMethod.Delete, $"/api/notifications/{id}");

    private sealed record UnreadCount(int Count);

    // ---- Admin -----------------------------------------------------------------

    public Task<List<OrderModel>?> GetAllOrdersAsync() =>
        GetAsync<List<OrderModel>>("/api/admin/orders");

    public Task<(bool ok, string? error)> UpdateOrderStatusAsync(int id, string status, string? note = null) =>
        SendWithErrorAsync(HttpMethod.Put, $"/api/admin/orders/{id}/status", new { status, note });

    public Task<AdminDashboardModel?> GetAdminDashboardAsync() =>
        GetAsync<AdminDashboardModel>("/api/admin/dashboard");

    public Task<ProductModel?> CreateProductAsync(string name, string description, decimal price,
        decimal? compareAtPrice, int stock, int? categoryId, List<string>? imageUrls) =>
        PostAsync<ProductModel>("/api/products", ProductBody(name, description, price,
            compareAtPrice, stock, categoryId, imageUrls));

    public Task<bool> UpdateProductAsync(int id, string name, string description, decimal price,
        decimal? compareAtPrice, int stock, int? categoryId, List<string>? imageUrls) =>
        SendAsync(HttpMethod.Put, $"/api/products/{id}", ProductBody(name, description, price,
            compareAtPrice, stock, categoryId, imageUrls));

    private static object ProductBody(string name, string description, decimal price,
        decimal? compareAtPrice, int stock, int? categoryId, List<string>? imageUrls) => new
        {
            name,
            description,
            price,
            compareAtPrice,
            stockQuantity = stock,
            categoryId,
            imageUrl = imageUrls?.FirstOrDefault() ?? "",
            imageUrls
        };

    public Task<bool> DeleteProductAsync(int id) =>
        SendAsync(HttpMethod.Delete, $"/api/products/{id}");

    public Task<bool> CreateCategoryAsync(string name) =>
        SendAsync(HttpMethod.Post, "/api/categories", new { name });

    public Task<bool> DeleteCategoryAsync(int id) =>
        SendAsync(HttpMethod.Delete, $"/api/categories/{id}");

    // ---- Plumbing --------------------------------------------------------------

    private async Task<T?> GetAsync<T>(string url)
    {
        try
        {
            var response = await http.GetAsync(url);
            return response.IsSuccessStatusCode
                ? await response.Content.ReadFromJsonAsync<T>(Json)
                : default;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return default;
        }
    }

    private async Task<T?> PostAsync<T>(string url, object body)
    {
        var (result, _) = await PostWithErrorAsync<T>(url, body);
        return result;
    }

    private async Task<(T?, string?)> PostWithErrorAsync<T>(string url, object body)
    {
        try
        {
            var response = await http.PostAsJsonAsync(url, body, Json);
            if (!response.IsSuccessStatusCode)
                return (default, await ReadErrorAsync(response));

            return (await response.Content.ReadFromJsonAsync<T>(Json), null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return (default, "Could not reach the server. Check your connection and try again.");
        }
        catch (JsonException)
        {
            return (default, "The server sent an unexpected response.");
        }
    }

    private async Task<bool> SendAsync(HttpMethod method, string url, object? body = null)
    {
        var (ok, _) = await SendWithErrorAsync(method, url, body);
        return ok;
    }

    private async Task<(bool, string?)> SendWithErrorAsync(HttpMethod method, string url, object? body = null)
    {
        try
        {
            using var request = new HttpRequestMessage(method, url);
            if (body != null) request.Content = JsonContent.Create(body, options: Json);

            var response = await http.SendAsync(request);
            return response.IsSuccessStatusCode
                ? (true, null)
                : (false, await ReadErrorAsync(response));
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return (false, "Could not reach the server. Check your connection and try again.");
        }
    }

    /// <summary>
    /// Pulls a human-readable message out of a failure response. The API returns bare
    /// strings from most handlers and a ProblemDetails object for model validation.
    /// </summary>
    private static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        try
        {
            var text = await response.Content.ReadAsStringAsync();
            if (string.IsNullOrWhiteSpace(text)) return DefaultMessage(response);

            if (text.TrimStart().StartsWith('{'))
            {
                using var doc = JsonDocument.Parse(text);
                if (doc.RootElement.TryGetProperty("errors", out var errors) &&
                    errors.ValueKind == JsonValueKind.Object)
                {
                    var first = errors.EnumerateObject().FirstOrDefault();
                    if (first.Value.ValueKind == JsonValueKind.Array &&
                        first.Value.GetArrayLength() > 0)
                        return first.Value[0].GetString() ?? DefaultMessage(response);
                }

                foreach (var name in new[] { "detail", "title", "error", "message" })
                    if (doc.RootElement.TryGetProperty(name, out var value) &&
                        value.ValueKind == JsonValueKind.String)
                        return value.GetString()!;

                return DefaultMessage(response);
            }

            return text.Trim('"');
        }
        catch
        {
            return DefaultMessage(response);
        }
    }

    private static string DefaultMessage(HttpResponseMessage response) => (int)response.StatusCode switch
    {
        401 => "Please sign in again.",
        403 => "You do not have permission to do that.",
        404 => "That item could not be found.",
        409 => "That conflicts with something that already exists.",
        429 => "Too many attempts. Please wait a moment and try again.",
        >= 500 => "The server had a problem. Please try again shortly.",
        _ => "Something went wrong. Please try again."
    };
}

/// <summary>Builds a query string, skipping null values and escaping the rest.</summary>
internal sealed class QueryBuilder
{
    private readonly List<string> _parts = [];

    public QueryBuilder Add(string name, object? value)
    {
        if (value == null) return this;
        var text = value switch
        {
            bool b => b ? "true" : "false",
            IFormattable f => f.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
            _ => value.ToString()
        };
        if (string.IsNullOrWhiteSpace(text)) return this;
        _parts.Add($"{name}={Uri.EscapeDataString(text)}");
        return this;
    }

    public override string ToString() => _parts.Count == 0 ? "" : "?" + string.Join('&', _parts);
}
