namespace RawWorld.App.ViewModels;

using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

public class RegisterViewModel : BaseViewModel
{
    private const int MinPasswordLength = 8;

    private readonly ApiService _api;

    private string _fullName = "";
    public string FullName
    {
        get => _fullName;
        set => SetProperty(ref _fullName, value);
    }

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

    private string _confirmPassword = "";
    public string ConfirmPassword
    {
        get => _confirmPassword;
        set => SetProperty(ref _confirmPassword, value);
    }

    public ICommand RegisterCommand { get; }
    public ICommand BackToLoginCommand { get; }

    public RegisterViewModel(ApiService api)
    {
        _api = api;
        RegisterCommand = AsyncCommand(RegisterAsync);
        BackToLoginCommand = AsyncCommand(() => GoToAsync("//login"));
    }

    private async Task RegisterAsync()
    {
        var problem = Validate();
        if (problem != null)
        {
            ErrorMessage = problem;
            return;
        }

        await RunAsync(async () =>
        {
            var result = await _api.RegisterAsync(
                new RegisterRequest(FullName.Trim(), Email.Trim(), Password));

            if (result == null)
            {
                ErrorMessage = "That email address is already registered, or the details were rejected.";
                return;
            }

            await SessionService.SetSessionAsync(result.AccessToken, result.RefreshToken, result.Role);
            Password = ConfirmPassword = "";

            if (Shell.Current is AppShell shell) shell.SetUserRole(result.Role);
            await GoToAsync("//home");
        }, "Could not create your account. Please try again.");
    }

    /// <summary>
    /// Mirrors the server's own rules so the obvious mistakes are caught without a
    /// round trip. The server validates independently -- this is convenience, not the
    /// actual constraint.
    /// </summary>
    private string? Validate()
    {
        if (string.IsNullOrWhiteSpace(FullName) || FullName.Trim().Length < 2)
            return "Enter your full name.";
        if (string.IsNullOrWhiteSpace(Email) || !Email.Contains('@') || !Email.Contains('.'))
            return "Enter a valid email address.";
        if (Password.Length < MinPasswordLength)
            return $"Your password must be at least {MinPasswordLength} characters.";
        if (Password != ConfirmPassword)
            return "The two passwords do not match.";
        return null;
    }
}
