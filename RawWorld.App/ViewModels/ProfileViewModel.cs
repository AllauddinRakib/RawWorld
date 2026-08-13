namespace RawWorld.App.ViewModels;

using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

public class ProfileViewModel : BaseViewModel
{
    private const int MinPasswordLength = 8;

    private readonly ApiService _api;

    public ProfileViewModel(ApiService api)
    {
        _api = api;
        IsAdmin = SessionService.IsAdmin;

        LoadCommand = AsyncCommand(LoadAsync);
        SaveProfileCommand = AsyncCommand(SaveProfileAsync);
        ChangePasswordCommand = AsyncCommand(ChangePasswordAsync);
        SignOutCommand = AsyncCommand(SignOutAsync);
        NavigateCommand = AsyncCommand<string>(NavigateAsync);
    }

    public ICommand LoadCommand { get; }
    public ICommand SaveProfileCommand { get; }
    public ICommand ChangePasswordCommand { get; }
    public ICommand SignOutCommand { get; }
    public ICommand NavigateCommand { get; }

    private ProfileModel? _profile;
    public ProfileModel? Profile
    {
        get => _profile;
        private set
        {
            if (!SetProperty(ref _profile, value)) return;
            OnPropertyChanged(nameof(HasProfile));
            OnPropertyChanged(nameof(OrderCountText));
        }
    }

    public bool HasProfile => Profile != null;

    /// <summary>The tiles want a plain string, and OrderCount lives on a model we do not own.</summary>
    public string OrderCountText => Profile?.OrderCount.ToString() ?? "0";

    private bool _isAdmin;
    public bool IsAdmin
    {
        get => _isAdmin;
        private set => SetProperty(ref _isAdmin, value);
    }

    private int _unreadCount;
    public int UnreadCount
    {
        get => _unreadCount;
        private set
        {
            if (!SetProperty(ref _unreadCount, value)) return;
            OnPropertyChanged(nameof(UnreadText));
            OnPropertyChanged(nameof(HasUnread));
        }
    }

    public bool HasUnread => UnreadCount > 0;
    public string UnreadText => UnreadCount > 99 ? "99+" : UnreadCount.ToString();

    // ---- Edit profile ----------------------------------------------------------

    private string _fullName = "";
    public string FullName
    {
        get => _fullName;
        set => SetProperty(ref _fullName, value);
    }

    private string _phoneNumber = "";
    public string PhoneNumber
    {
        get => _phoneNumber;
        set => SetProperty(ref _phoneNumber, value);
    }

    private string? _profileError;
    public string? ProfileError
    {
        get => _profileError;
        private set
        {
            if (!SetProperty(ref _profileError, value)) return;
            OnPropertyChanged(nameof(HasProfileError));
        }
    }

    public bool HasProfileError => !string.IsNullOrWhiteSpace(ProfileError);

    private string? _profileSuccess;
    public string? ProfileSuccess
    {
        get => _profileSuccess;
        private set
        {
            if (!SetProperty(ref _profileSuccess, value)) return;
            OnPropertyChanged(nameof(HasProfileSuccess));
        }
    }

    public bool HasProfileSuccess => !string.IsNullOrWhiteSpace(ProfileSuccess);

    // ---- Change password -------------------------------------------------------

    private string _currentPassword = "";
    public string CurrentPassword
    {
        get => _currentPassword;
        set => SetProperty(ref _currentPassword, value);
    }

    private string _newPassword = "";
    public string NewPassword
    {
        get => _newPassword;
        set => SetProperty(ref _newPassword, value);
    }

    private string _confirmPassword = "";
    public string ConfirmPassword
    {
        get => _confirmPassword;
        set => SetProperty(ref _confirmPassword, value);
    }

    private string? _passwordError;
    public string? PasswordError
    {
        get => _passwordError;
        private set
        {
            if (!SetProperty(ref _passwordError, value)) return;
            OnPropertyChanged(nameof(HasPasswordError));
        }
    }

    public bool HasPasswordError => !string.IsNullOrWhiteSpace(PasswordError);

    private string? _passwordSuccess;
    public string? PasswordSuccess
    {
        get => _passwordSuccess;
        private set
        {
            if (!SetProperty(ref _passwordSuccess, value)) return;
            OnPropertyChanged(nameof(HasPasswordSuccess));
        }
    }

    public bool HasPasswordSuccess => !string.IsNullOrWhiteSpace(PasswordSuccess);

    // ---- Work ------------------------------------------------------------------

    private Task LoadAsync() => RunAsync(async () =>
    {
        IsAdmin = SessionService.IsAdmin;

        var profile = await _api.GetProfileAsync();
        if (profile == null)
        {
            ErrorMessage = "We could not load your account details. Please try again.";
            return;
        }

        Profile = profile;
        FullName = profile.FullName;
        PhoneNumber = profile.PhoneNumber ?? "";
        UnreadCount = await _api.GetUnreadNotificationCountAsync();
    }, "We could not load your account details. Please try again.");

    private async Task SaveProfileAsync()
    {
        ProfileError = null;
        ProfileSuccess = null;

        if (string.IsNullOrWhiteSpace(FullName))
        {
            ProfileError = "Please enter your full name.";
            return;
        }

        await RunAsync(async () =>
        {
            var phone = string.IsNullOrWhiteSpace(PhoneNumber) ? null : PhoneNumber.Trim();
            var (ok, error) = await _api.UpdateProfileAsync(FullName.Trim(), phone);
            if (!ok)
            {
                ProfileError = error ?? "We could not save your details. Please try again.";
                return;
            }

            ProfileSuccess = "Your details have been saved.";

            // Re-read rather than patching the local copy so the header and stats stay
            // in step with whatever the server actually stored.
            var refreshed = await _api.GetProfileAsync();
            if (refreshed == null) return;

            Profile = refreshed;
            FullName = refreshed.FullName;
            PhoneNumber = refreshed.PhoneNumber ?? "";
        });
    }

    private async Task ChangePasswordAsync()
    {
        PasswordError = null;
        PasswordSuccess = null;

        if (string.IsNullOrWhiteSpace(CurrentPassword))
        {
            PasswordError = "Enter your current password.";
            return;
        }

        if (string.IsNullOrWhiteSpace(NewPassword) || NewPassword.Length < MinPasswordLength)
        {
            PasswordError = $"Your new password must be at least {MinPasswordLength} characters.";
            return;
        }

        if (NewPassword != ConfirmPassword)
        {
            PasswordError = "The new password and its confirmation do not match.";
            return;
        }

        if (NewPassword == CurrentPassword)
        {
            PasswordError = "Your new password must be different from your current one.";
            return;
        }

        await RunAsync(async () =>
        {
            var (ok, error) = await _api.ChangePasswordAsync(CurrentPassword, NewPassword);
            if (!ok)
            {
                PasswordError = error ?? "We could not change your password. Please try again.";
                return;
            }

            CurrentPassword = "";
            NewPassword = "";
            ConfirmPassword = "";
            PasswordSuccess = "Password changed. You have been signed out on your other devices.";
        });
    }

    private async Task SignOutAsync()
    {
        var confirmed = await ConfirmAsync(
            "Sign out", "Sign out of Raw World on this device?", "Sign out", "Stay");
        if (!confirmed) return;

        await AppShell.SignOutAsync(_api);
    }

    private static async Task NavigateAsync(string route)
    {
        if (string.IsNullOrWhiteSpace(route)) return;
        await GoToAsync(route);
    }
}
