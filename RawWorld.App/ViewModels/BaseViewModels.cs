namespace RawWorld.App.ViewModels;

using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

public class BaseViewModel : INotifyPropertyChanged
{
    private bool _isBusy;
    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (!SetProperty(ref _isBusy, value)) return;
            OnPropertyChanged(nameof(IsNotBusy));
        }
    }

    public bool IsNotBusy => !IsBusy;

    private string? _errorMessage;
    /// <summary>Set to show an inline error banner; cleared at the start of each load.</summary>
    public string? ErrorMessage
    {
        get => _errorMessage;
        set
        {
            if (!SetProperty(ref _errorMessage, value)) return;
            OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    /// <summary>Assigns a backing field and raises PropertyChanged only when the value actually changes.</summary>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }

    /// <summary>
    /// Runs a load operation with the busy flag and a single place to catch failures.
    /// Without this every screen either repeated the same try/catch or -- more often --
    /// left IsBusy stuck true when something threw.
    /// </summary>
    protected async Task RunAsync(Func<Task> work, string? failureMessage = null)
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorMessage = null;
        try
        {
            await work();
        }
        catch (Exception ex)
        {
            ErrorMessage = failureMessage ?? ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    protected static Task AlertAsync(string title, string message, string cancel = "OK") =>
        Shell.Current?.DisplayAlert(title, message, cancel) ?? Task.CompletedTask;

    protected static Task<bool> ConfirmAsync(string title, string message,
        string accept = "Yes", string cancel = "No") =>
        Shell.Current?.DisplayAlert(title, message, accept, cancel) ?? Task.FromResult(false);

    protected static Task GoToAsync(string route) =>
        Shell.Current?.GoToAsync(route) ?? Task.CompletedTask;

    /// <summary>Creates a command that ignores re-entrant taps while it is already running.</summary>
    protected static ICommand AsyncCommand(Func<Task> execute)
    {
        var running = false;
        return new Command(async () =>
        {
            if (running) return;
            running = true;
            try { await execute(); }
            finally { running = false; }
        });
    }

    protected static ICommand AsyncCommand<T>(Func<T, Task> execute)
    {
        var running = false;
        return new Command<T>(async parameter =>
        {
            if (running) return;
            running = true;
            try { await execute(parameter); }
            finally { running = false; }
        });
    }
}
