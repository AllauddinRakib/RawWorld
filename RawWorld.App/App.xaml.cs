namespace RawWorld.App;

using RawWorld.App.Services;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var shell = new AppShell();

        // Restoring the session was never wired up: tokens were written to secure
        // storage at login and never read back, so every launch started signed out
        // even though a valid refresh token was sitting on the device.
        _ = RestoreSessionAsync(shell);

        return new Window(shell);
    }

    private static async Task RestoreSessionAsync(Shell shell)
    {
        await SessionService.LoadFromStorageAsync();

        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            if (SessionService.IsLoggedIn)
            {
                if (shell is AppShell appShell) appShell.SetUserRole(SessionService.Role);
                await shell.GoToAsync("//home");
            }
            else
            {
                await shell.GoToAsync("//login");
            }
        });
    }
}
