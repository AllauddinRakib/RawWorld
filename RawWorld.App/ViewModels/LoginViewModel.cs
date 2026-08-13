namespace RawWorld.App.ViewModels;

using System.Windows.Input;
using RawWorld.App.Services;

public class LoginViewModel : BaseViewModel
{
    private readonly ApiService _api;

    private string _email = "";
    public string Email
    {
        get => _email;
        set => SetProperty(ref _email, value);
    }

    private string _password = "";
    public string Password
    {
        get => _password;
        set => SetProperty(ref _password, value);
    }

    public ICommand LoginCommand { get; }
    public ICommand RegisterCommand { get; }

    public LoginViewModel(ApiService api)
    {
        _api = api;
        LoginCommand = AsyncCommand(SignInAsync);
        RegisterCommand = AsyncCommand(() => GoToAsync("//register"));
    }

    private async Task SignInAsync()
    {
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            ErrorMessage = "Enter your email and password.";
            return;
        }

        await RunAsync(async () =>
        {
            var result = await _api.LoginAsync(Email.Trim(), Password);
            if (result == null)
            {
                // The API answers unknown email, wrong password and locked-out account
                // identically, so this message must stay vague on purpose.
                ErrorMessage = "Invalid email or password.";
                return;
            }

            await SessionService.SetSessionAsync(result.AccessToken, result.RefreshToken, result.Role);
            Password = "";

            // A single sign-in for everyone; the shell decides which tabs the role can
            // see. The old build had separate Customer and Admin buttons that rejected
            // each other's accounts, which was a UI rule, not a security boundary --
            // the server authorises every request by role regardless.
            if (Shell.Current is AppShell shell) shell.SetUserRole(result.Role);

            await GoToAsync("//home");
        }, "Could not sign in. Please try again.");
    }
}
