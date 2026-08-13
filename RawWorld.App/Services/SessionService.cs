namespace RawWorld.App.Services;

public static class SessionService
{
    private const string AccessKey = "access_token";
    private const string RefreshKey = "refresh_token";
    private const string RoleKey = "role";

    public static string? AccessToken { get; private set; }
    public static string? RefreshToken { get; private set; }
    public static string? Role { get; private set; }

    public static bool IsLoggedIn => AccessToken != null;
    public static bool IsAdmin => Role == "Admin";

    /// <summary>
    /// Raised when the session ends because the server stopped accepting our tokens
    /// (refresh failed or was revoked). The shell listens for this and returns to the
    /// login page, so an expired session cannot leave the user on a page whose data
    /// silently fails to load.
    /// </summary>
    public static event Action? SessionExpired;

    public static async Task SetSessionAsync(string access, string refresh, string role)
    {
        AccessToken = access;
        RefreshToken = refresh;
        Role = role;

        // Previously these three writes were fire-and-forget, so a crash or a fast
        // navigation could persist a partial session.
        await SecureStorage.Default.SetAsync(AccessKey, access);
        await SecureStorage.Default.SetAsync(RefreshKey, refresh);
        await SecureStorage.Default.SetAsync(RoleKey, role);
    }

    /// <summary>Updates the in-memory and stored tokens after a silent refresh.</summary>
    public static async Task UpdateTokensAsync(string access, string refresh, string role) =>
        await SetSessionAsync(access, refresh, role);

    public static async Task LoadFromStorageAsync()
    {
        try
        {
            AccessToken = await SecureStorage.Default.GetAsync(AccessKey);
            RefreshToken = await SecureStorage.Default.GetAsync(RefreshKey);
            Role = await SecureStorage.Default.GetAsync(RoleKey);
        }
        catch
        {
            // SecureStorage throws if the platform keystore entry can no longer be
            // decrypted (app reinstall, restored backup, changed screen lock). Treat
            // that as "no session" rather than failing to start.
            Clear();
        }
    }

    public static void Clear()
    {
        AccessToken = RefreshToken = Role = null;
        SecureStorage.Default.Remove(AccessKey);
        SecureStorage.Default.Remove(RefreshKey);
        SecureStorage.Default.Remove(RoleKey);
    }

    /// <summary>Clears the session and notifies listeners. Safe to call from any thread.</summary>
    public static void Expire()
    {
        if (!IsLoggedIn) return;
        Clear();
        SessionExpired?.Invoke();
    }
}
