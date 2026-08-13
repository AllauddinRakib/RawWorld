namespace RawWorld.App.Services;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using RawWorld.App.Models;

/// <summary>
/// Attaches the access token to every API call and, when the server rejects it,
/// silently exchanges the refresh token and replays the request once.
///
/// Before this existed the app simply stopped working once the access token expired:
/// requests returned 401, the UI showed empty lists, and the only fix was to force
/// quit and sign in again. Refresh tokens were issued but never used.
/// </summary>
public sealed class AuthTokenHandler : DelegatingHandler
{
    /// <summary>
    /// Serialises refresh attempts. Several screens load at once, so without this a
    /// burst of 401s would each start their own refresh; the losers would present a
    /// token that rotation has already revoked, which the server now treats as reuse
    /// and answers by revoking the whole family -- signing the user out.
    /// </summary>
    private static readonly SemaphoreSlim RefreshGate = new(1, 1);

    private readonly HttpClient _refreshClient;

    public AuthTokenHandler()
    {
        // Deliberately its own client with no handler chain: refreshing through this
        // same handler would recurse on failure.
        _refreshClient = new HttpClient(ApiConfig.CreateTransport())
        {
            BaseAddress = new Uri(ApiConfig.BaseUrl),
            Timeout = ApiConfig.Timeout
        };
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken ct)
    {
        // Buffer the body up front so the request can be replayed; a streamed content
        // cannot be sent twice.
        if (request.Content != null) await request.Content.LoadIntoBufferAsync();

        ApplyToken(request);
        var response = await base.SendAsync(request, ct);

        if (response.StatusCode != HttpStatusCode.Unauthorized || IsAuthEndpoint(request))
            return response;

        var tokenUsed = SessionService.AccessToken;
        if (!await TryRefreshAsync(tokenUsed, ct))
        {
            SessionService.Expire();
            return response;
        }

        response.Dispose();

        var retry = await CloneAsync(request);
        ApplyToken(retry);
        return await base.SendAsync(retry, ct);
    }

    private static void ApplyToken(HttpRequestMessage request)
    {
        var token = SessionService.AccessToken;
        request.Headers.Authorization =
            token == null ? null : new AuthenticationHeaderValue("Bearer", token);
    }

    private static bool IsAuthEndpoint(HttpRequestMessage request) =>
        request.RequestUri?.AbsolutePath.Contains("/api/auth/", StringComparison.OrdinalIgnoreCase) == true;

    private async Task<bool> TryRefreshAsync(string? tokenThatFailed, CancellationToken ct)
    {
        await RefreshGate.WaitAsync(ct);
        try
        {
            // Another request refreshed while we queued, so our 401 is already stale.
            if (SessionService.AccessToken != tokenThatFailed) return SessionService.IsLoggedIn;

            var refreshToken = SessionService.RefreshToken;
            if (string.IsNullOrEmpty(refreshToken)) return false;

            var response = await _refreshClient.PostAsJsonAsync(
                "/api/auth/refresh", new { refreshToken }, ct);
            if (!response.IsSuccessStatusCode) return false;

            var tokens = await response.Content.ReadFromJsonAsync<AuthResponse>(ct);
            if (tokens == null) return false;

            await SessionService.UpdateTokensAsync(tokens.AccessToken, tokens.RefreshToken, tokens.Role);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            // A refresh that failed for network reasons is not an authentication
            // failure -- do not destroy the session over it.
            return false;
        }
        finally
        {
            RefreshGate.Release();
        }
    }

    private static async Task<HttpRequestMessage> CloneAsync(HttpRequestMessage request)
    {
        var clone = new HttpRequestMessage(request.Method, request.RequestUri)
        {
            Version = request.Version
        };

        if (request.Content != null)
        {
            var body = await request.Content.ReadAsByteArrayAsync();
            clone.Content = new ByteArrayContent(body);
            foreach (var header in request.Content.Headers)
                clone.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
        }

        foreach (var header in request.Headers)
            clone.Headers.TryAddWithoutValidation(header.Key, header.Value);

        return clone;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _refreshClient.Dispose();
        base.Dispose(disposing);
    }
}
