namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

public class AddressListViewModel : BaseViewModel
{
    private readonly ApiService _api;

    public AddressListViewModel(ApiService api)
    {
        _api = api;
        LoadCommand = AsyncCommand(LoadAsync);
        AddCommand = AsyncCommand(AddAsync);
        EditCommand = AsyncCommand<AddressModel>(EditAsync);
        SetDefaultCommand = AsyncCommand<AddressModel>(SetDefaultAsync);
        DeleteCommand = AsyncCommand<AddressModel>(DeleteAsync);
    }

    public ObservableCollection<AddressModel> Addresses { get; } = [];

    public ICommand LoadCommand { get; }
    public ICommand AddCommand { get; }
    public ICommand EditCommand { get; }
    public ICommand SetDefaultCommand { get; }
    public ICommand DeleteCommand { get; }

    private Task LoadAsync() => RunAsync(async () =>
    {
        var addresses = await _api.GetAddressesAsync();
        if (addresses == null)
        {
            Addresses.Clear();
            ErrorMessage = "We could not load your addresses. Please try again.";
            return;
        }

        Addresses.Clear();
        foreach (var address in addresses) Addresses.Add(address);
    }, "We could not load your addresses. Please try again.");

    private static Task AddAsync() => GoToAsync("addressedit");

    private static Task EditAsync(AddressModel address) =>
        address == null ? Task.CompletedTask : GoToAsync($"addressedit?id={address.Id}");

    private async Task SetDefaultAsync(AddressModel address)
    {
        if (address == null || address.IsDefault) return;

        var ok = await _api.SetDefaultAddressAsync(address.Id);

        // Reload first: the server clears the previous default, so a local patch would
        // leave two addresses badged.
        await LoadAsync();
        if (!ok) ErrorMessage = "That address could not be made your default.";
    }

    private async Task DeleteAsync(AddressModel address)
    {
        if (address == null) return;

        var confirmed = await ConfirmAsync(
            "Delete address",
            $"Delete \"{address.Label}\"? This cannot be undone.",
            "Delete", "Keep");
        if (!confirmed) return;

        var ok = await _api.DeleteAddressAsync(address.Id);
        await LoadAsync();
        if (!ok) ErrorMessage = "That address could not be deleted.";
    }
}
