namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

public class AdminDashboardViewModel : BaseViewModel
{
    private readonly ApiService _api;

    private AdminDashboardModel? _dashboard;
    public AdminDashboardModel? Dashboard
    {
        get => _dashboard;
        set { _dashboard = value; OnPropertyChanged(); }
    }

    public ObservableCollection<KeyValuePair<string, int>> StatusBreakdown { get; } = [];
    public ICommand LoadCommand { get; }

    public AdminDashboardViewModel(ApiService api)
    {
        _api = api;
        LoadCommand = new Command(async () => await Load());
    }

    private async Task Load()
    {
        IsBusy = true;
        try
        {
            Dashboard = await _api.GetAdminDashboardAsync();
            StatusBreakdown.Clear();
            foreach (var kvp in Dashboard?.OrdersByStatus ?? new Dictionary<string, int>())
                StatusBreakdown.Add(kvp);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        IsBusy = false;
    }
}
