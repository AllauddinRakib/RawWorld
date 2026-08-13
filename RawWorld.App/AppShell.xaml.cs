namespace RawWorld.App;

using RawWorld.App.Pages;
using RawWorld.App.Services;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        // Pages reached by pushing rather than by tab.
        Routing.RegisterRoute("productdetail", typeof(ProductDetailPage));
        Routing.RegisterRoute("orderdetail", typeof(OrderDetailPage));
        Routing.RegisterRoute("checkout", typeof(CheckoutPage));
        Routing.RegisterRoute("search", typeof(SearchPage));
        Routing.RegisterRoute("deals", typeof(DealsPage));
        Routing.RegisterRoute("wishlist", typeof(WishlistPage));
        Routing.RegisterRoute("notifications", typeof(NotificationsPage));
        Routing.RegisterRoute("addresses", typeof(AddressListPage));
        Routing.RegisterRoute("addressedit", typeof(AddressEditPage));

        SetUserRole(null);

        // When the server stops accepting our tokens there is nothing useful left on
        // screen, so return to the login page instead of showing pages that silently
        // fail to load.
        SessionService.SessionExpired += OnSessionExpired;
    }

    public void SetUserRole(string? role)
    {
        var isAdmin = role == "Admin";
        AdminTab.IsVisible = isAdmin;
        ManageTab.IsVisible = isAdmin;
        DashboardTab.IsVisible = isAdmin;
    }

    private void OnSessionExpired() =>
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            SetUserRole(null);
            await DisplayAlert("Signed out", "Your session has expired. Please sign in again.", "OK");
            await GoToAsync("//login");
        });

    /// <summary>Signs out locally and tells the server to revoke the refresh-token chain.</summary>
    public static async Task SignOutAsync(ApiService api)
    {
        var refreshToken = SessionService.RefreshToken;
        if (!string.IsNullOrEmpty(refreshToken))
            await api.LogoutAsync(refreshToken);

        SessionService.Clear();

        if (Current is AppShell shell) shell.SetUserRole(null);
        await Current.GoToAsync("//login");
    }
}
