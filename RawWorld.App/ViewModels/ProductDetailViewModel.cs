namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

[QueryProperty(nameof(Id), "id")]
public class ProductDetailViewModel : BaseViewModel
{
    private readonly ApiService _api;

    public int Id { get; set; }

    private ProductModel? _product;
    public ProductModel? Product
    {
        get => _product;
        set { _product = value; OnPropertyChanged(); }
    }

    public ObservableCollection<ReviewModel> Reviews { get; } = [];

    private bool _isWishlisted;
    public bool IsWishlisted
    {
        get => _isWishlisted;
        set { _isWishlisted = value; OnPropertyChanged(); OnPropertyChanged(nameof(WishlistLabel)); }
    }

    public string WishlistLabel => IsWishlisted ? "♥ In Wishlist" : "♡ Add to Wishlist";

    private int _quantity = 1;
    public int Quantity
    {
        get => _quantity;
        set { _quantity = value < 1 ? 1 : value; OnPropertyChanged(); }
    }

    public string NewReviewRating { get; set; } = "5";
    public string NewReviewComment { get; set; } = "";

    public ICommand LoadCommand { get; }
    public ICommand AddToCartCommand { get; }
    public ICommand IncreaseQtyCommand { get; }
    public ICommand DecreaseQtyCommand { get; }
    public ICommand ToggleWishlistCommand { get; }
    public ICommand SubmitReviewCommand { get; }

    public ProductDetailViewModel(ApiService api)
    {
        _api = api;
        LoadCommand = new Command(async () => await Load());
        AddToCartCommand = new Command(async () => await AddToCart());
        IncreaseQtyCommand = new Command(() => Quantity++);
        DecreaseQtyCommand = new Command(() => Quantity--);
        ToggleWishlistCommand = new Command(async () => await ToggleWishlist());
        SubmitReviewCommand = new Command(async () => await SubmitReview());
    }

    private async Task Load()
    {
        IsBusy = true;
        try
        {
            Product = await _api.GetProductAsync(Id);

            var reviews = await _api.GetReviewsAsync(Id);
            Reviews.Clear();
            foreach (var r in reviews ?? []) Reviews.Add(r);

            var wishlist = await _api.GetWishlistAsync();
            IsWishlisted = wishlist?.Any(p => p.Id == Id) ?? false;
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        IsBusy = false;
    }

    private async Task AddToCart()
    {
        await _api.AddToCartAsync(Id, Quantity);
        await Shell.Current.DisplayAlert("Cart", $"Added {Quantity} to cart!", "OK");
    }

    private async Task ToggleWishlist()
    {
        if (IsWishlisted) await _api.RemoveFromWishlistAsync(Id);
        else await _api.AddToWishlistAsync(Id);
        IsWishlisted = !IsWishlisted;
    }

    private async Task SubmitReview()
    {
        if (!int.TryParse(NewReviewRating, out var rating) || rating < 1 || rating > 5)
        {
            await Shell.Current.DisplayAlert("Error", "Rating must be between 1 and 5", "OK");
            return;
        }

        IsBusy = true;
        var success = await _api.AddReviewAsync(Id, rating, NewReviewComment);
        IsBusy = false;

        if (!success)
        {
            await Shell.Current.DisplayAlert("Error", "Could not submit review. You may have already reviewed this product.", "OK");
            return;
        }

        NewReviewComment = "";
        OnPropertyChanged(nameof(NewReviewComment));
        await Load();
    }
}
