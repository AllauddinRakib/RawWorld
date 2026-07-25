namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

public class CartViewModel : BaseViewModel
{
    private readonly ApiService _api;
    public ObservableCollection<CartItemModel> Items { get; } = [];
    public decimal Subtotal => Items.Sum(i => (i.Product?.Price ?? 0) * i.Quantity);
    public decimal FinalTotal => Subtotal - DiscountAmount;

    public string CouponCode { get; set; } = "";

    private decimal _discountAmount;
    public decimal DiscountAmount
    {
        get => _discountAmount;
        set { _discountAmount = value; OnPropertyChanged(); OnPropertyChanged(nameof(FinalTotal)); OnPropertyChanged(nameof(HasDiscount)); }
    }

    public bool HasDiscount => DiscountAmount > 0;
    public string? AppliedCouponCode { get; private set; }

    public ICommand LoadCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand ApplyCouponCommand { get; }
    public ICommand CheckoutCommand { get; }

    public CartViewModel(ApiService api)
    {
        _api = api;
        LoadCommand = new Command(async () => await Load());
        RemoveCommand = new Command<int>(async id => await Remove(id));
        ApplyCouponCommand = new Command(async () => await ApplyCoupon());
        CheckoutCommand = new Command(async () => await Checkout());
    }

    private async Task Load()
    {
        IsBusy = true;
        var items = await _api.GetCartAsync();
        Items.Clear();
        foreach (var i in items ?? []) Items.Add(i);
        DiscountAmount = 0;
        AppliedCouponCode = null;
        OnPropertyChanged(nameof(Subtotal));
        OnPropertyChanged(nameof(FinalTotal));
        IsBusy = false;
    }

    private async Task Remove(int productId)
    {
        await _api.RemoveFromCartAsync(productId);
        await Load();
    }

    private async Task ApplyCoupon()
    {
        if (string.IsNullOrWhiteSpace(CouponCode))
        {
            await Shell.Current.DisplayAlert("Coupon", "Enter a coupon code first", "OK");
            return;
        }

        IsBusy = true;
        var result = await _api.ValidateCouponAsync(CouponCode, Subtotal);
        IsBusy = false;

        if (result == null || !result.IsValid)
        {
            DiscountAmount = 0;
            AppliedCouponCode = null;
            await Shell.Current.DisplayAlert("Coupon", result?.Error ?? "Could not validate coupon", "OK");
            return;
        }

        DiscountAmount = result.DiscountAmount;
        AppliedCouponCode = CouponCode;
        await Shell.Current.DisplayAlert("Coupon Applied", $"You saved £{DiscountAmount:F2}!", "OK");
    }

    private async Task Checkout()
    {
        if (Items.Count == 0)
        {
            await Shell.Current.DisplayAlert("Cart", "Your cart is empty", "OK");
            return;
        }
        try
        {
            var coupon = Uri.EscapeDataString(AppliedCouponCode ?? "");
            await Shell.Current.GoToAsync($"payment?total={FinalTotal}&coupon={coupon}");
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
    }
}
