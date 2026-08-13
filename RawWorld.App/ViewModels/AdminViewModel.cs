namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

public class AdminViewModel : BaseViewModel
{
    private readonly ApiService _api;
    public ObservableCollection<OrderModel> Orders { get; } = [];
    public ICommand LoadCommand { get; }
    public ICommand UpdateStatusCommand { get; }

    public AdminViewModel(ApiService api)
    {
        _api = api;
        LoadCommand = new Command(async () => await Load());
        UpdateStatusCommand = new Command<OrderModel>(async o => await UpdateStatus(o));
    }

    private async Task Load()
    {
        IsBusy = true;
        var list = await _api.GetAllOrdersAsync();
        Orders.Clear();
        foreach (var o in list ?? []) Orders.Add(o);
        IsBusy = false;
    }

    private async Task UpdateStatus(OrderModel order)
    {
        // Only transitions the server will accept are offered. It enforces the same
        // rules regardless, but showing options that always fail is just confusing.
        var statuses = order.Status switch
        {
            "Pending" => new[] { "Processing", "Shipped", "Cancelled" },
            "Processing" => ["Shipped", "Cancelled"],
            "Shipped" => ["Delivered"],
            _ => []
        };

        if (statuses.Length == 0)
        {
            await Shell.Current.DisplayAlert("Order #" + order.Id,
                $"An order that is '{order.Status}' cannot change status.", "OK");
            return;
        }

        var choice = await Shell.Current.DisplayActionSheet(
            $"Update Order #{order.Id}", "Cancel", null, statuses);
        if (choice == null || choice == "Cancel") return;

        var (ok, error) = await _api.UpdateOrderStatusAsync(order.Id, choice);
        if (!ok) await Shell.Current.DisplayAlert("Could not update", error ?? "Please try again.", "OK");
        await Load();
    }
}