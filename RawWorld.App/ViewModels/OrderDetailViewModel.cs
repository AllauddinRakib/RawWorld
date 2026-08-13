namespace RawWorld.App.ViewModels;

using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

[QueryProperty(nameof(Id), "id")]
public class OrderDetailViewModel : BaseViewModel
{
    private readonly ApiService _api;

    public int Id { get; set; }

    private OrderModel? _order;
    public OrderModel? Order
    {
        get => _order;
        set { _order = value; OnPropertyChanged(); }
    }

    public ICommand LoadCommand { get; }
    public ICommand CancelCommand { get; }

    public OrderDetailViewModel(ApiService api)
    {
        _api = api;
        LoadCommand = new Command(async () => await Load());
        CancelCommand = new Command(async () => await Cancel());
    }

    private async Task Load()
    {
        IsBusy = true;
        try
        {
            Order = await _api.GetOrderAsync(Id);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        IsBusy = false;
    }

    private async Task Cancel()
    {
        bool confirm = await Shell.Current.DisplayAlert(
            "Cancel Order", $"Cancel order #{Id}? Stock will be restored.", "Yes", "No");
        if (!confirm) return;

        IsBusy = true;
        var (success, error) = await _api.CancelOrderAsync(Id);
        IsBusy = false;

        if (!success)
        {
            // The server explains why (already shipped, already cancelled, someone else
            // moved it) -- that is more useful than a generic message.
            await Shell.Current.DisplayAlert("Could not cancel",
                error ?? "This order can no longer be cancelled.", "OK");
            await Load();
            return;
        }
        await Load();
    }
}
