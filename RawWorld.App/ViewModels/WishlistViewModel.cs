namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

public class WishlistViewModel : BaseViewModel
{
    private readonly ApiService _api;
    public ObservableCollection<ProductModel> Items { get; } = [];

    public ICommand LoadCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand AddToCartCommand { get; }
    public ICommand ViewDetailsCommand { get; }

    public WishlistViewModel(ApiService api)
    {
        _api = api;
        LoadCommand = new Command(async () => await Load());
        RemoveCommand = new Command<int>(async id => await Remove(id));
        AddToCartCommand = new Command<int>(async id => await AddToCart(id));
        ViewDetailsCommand = new Command<int>(async id =>
            await Shell.Current.GoToAsync($"productdetail?id={id}"));
    }

    private async Task Load()
    {
        IsBusy = true;
        try
        {
            var items = await _api.GetWishlistAsync();
            Items.Clear();
            foreach (var p in items ?? []) Items.Add(p);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        IsBusy = false;
    }

    private async Task Remove(int productId)
    {
        await _api.RemoveFromWishlistAsync(productId);
        await Load();
    }

    private async Task AddToCart(int productId)
    {
        await _api.AddToCartAsync(productId);
        await Shell.Current.DisplayAlert("Cart", "Item added to cart!", "OK");
    }
}
