namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

public class CartViewModel : BaseViewModel
{
    private readonly ApiService _api;

    /// <summary>
    /// The coupon the shopper applied here. Checkout reads it and validates it again
    /// against the live subtotal instead of receiving it through navigation, so a code
    /// that stopped applying after a cart change can never reach the order.
    /// </summary>
    internal static string? LastAppliedCoupon { get; set; }

    public ObservableCollection<CartItemModel> Items { get; } = [];
    public ObservableCollection<SavedCartItemModel> SavedItems { get; } = [];

    public ICommand LoadCommand { get; }
    public ICommand IncreaseCommand { get; }
    public ICommand DecreaseCommand { get; }
    public ICommand SaveForLaterCommand { get; }
    public ICommand RemoveCommand { get; }
    public ICommand MoveToCartCommand { get; }
    public ICommand RemoveSavedCommand { get; }
    public ICommand ApplyCouponCommand { get; }
    public ICommand RemoveCouponCommand { get; }
    public ICommand CheckoutCommand { get; }
    public ICommand ShopCommand { get; }

    public CartViewModel(ApiService api)
    {
        _api = api;

        LoadCommand = AsyncCommand(() => RunAsync(ReloadAsync, "Could not load your cart."));
        IncreaseCommand = AsyncCommand<CartItemModel>(item => ChangeQuantityAsync(item, 1));
        DecreaseCommand = AsyncCommand<CartItemModel>(item => ChangeQuantityAsync(item, -1));
        SaveForLaterCommand = AsyncCommand<CartItemModel>(SaveForLaterAsync);
        RemoveCommand = AsyncCommand<CartItemModel>(RemoveAsync);
        MoveToCartCommand = AsyncCommand<SavedCartItemModel>(MoveToCartAsync);
        RemoveSavedCommand = AsyncCommand<SavedCartItemModel>(RemoveSavedAsync);
        ApplyCouponCommand = AsyncCommand(ApplyCouponAsync);
        RemoveCouponCommand = new Command(() =>
        {
            DropCoupon(null);
            CouponCode = "";
        });
        CheckoutCommand = AsyncCommand(() => GoToAsync("checkout"));
        ShopCommand = AsyncCommand(() => GoToAsync("//products"));
    }

    // ---- Totals, recomputed from the live lines ---------------------------------

    public decimal Subtotal => Items.Sum(i => i.LineTotal);
    public string SubtotalText => $"£{Subtotal:F2}";

    private decimal _discountAmount;
    public decimal DiscountAmount
    {
        get => _discountAmount;
        private set
        {
            if (!SetProperty(ref _discountAmount, value)) return;
            OnPropertyChanged(nameof(DiscountText));
            OnPropertyChanged(nameof(HasDiscount));
            OnPropertyChanged(nameof(Total));
            OnPropertyChanged(nameof(TotalText));
        }
    }

    public bool HasDiscount => DiscountAmount > 0;
    public string DiscountText => $"-£{DiscountAmount:F2}";
    public decimal Total => Math.Max(0m, Subtotal - DiscountAmount);
    public string TotalText => $"£{Total:F2}";

    public bool HasItems => Items.Count > 0;
    public bool IsEmpty => Items.Count == 0;
    public bool HasSavedItems => SavedItems.Count > 0;

    /// <summary>The saved list sits inside a scrolling footer, so it is sized to fit rather than scrolled itself.</summary>
    public double SavedListHeight => SavedItems.Count * 96;

    // ---- Coupon ------------------------------------------------------------------

    private string _couponCode = "";
    public string CouponCode
    {
        get => _couponCode;
        set => SetProperty(ref _couponCode, value);
    }

    private string? _appliedCoupon;
    public string? AppliedCoupon
    {
        get => _appliedCoupon;
        private set
        {
            if (!SetProperty(ref _appliedCoupon, value)) return;
            OnPropertyChanged(nameof(HasAppliedCoupon));
            OnPropertyChanged(nameof(HasNoAppliedCoupon));
            OnPropertyChanged(nameof(AppliedCouponText));
            OnPropertyChanged(nameof(DiscountLabel));
        }
    }

    public bool HasAppliedCoupon => !string.IsNullOrWhiteSpace(AppliedCoupon);
    public bool HasNoAppliedCoupon => !HasAppliedCoupon;
    public string AppliedCouponText => HasAppliedCoupon ? $"Code {AppliedCoupon} applied" : "";
    public string DiscountLabel => HasAppliedCoupon ? $"Discount ({AppliedCoupon})" : "Discount";

    // ---- Loading -----------------------------------------------------------------

    private async Task ReloadAsync()
    {
        var cart = await _api.GetCartAsync();
        Items.Clear();
        foreach (var item in cart ?? []) Items.Add(item);

        var saved = await _api.GetSavedItemsAsync();
        SavedItems.Clear();
        foreach (var item in saved ?? []) SavedItems.Add(item);

        RaiseTotals();

        if (cart is null)
        {
            ErrorMessage = "Could not load your cart. Check your connection and try again.";
            return;
        }

        await RevalidateCouponAsync();
    }

    private void RaiseTotals()
    {
        OnPropertyChanged(nameof(Subtotal));
        OnPropertyChanged(nameof(SubtotalText));
        OnPropertyChanged(nameof(Total));
        OnPropertyChanged(nameof(TotalText));
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(HasSavedItems));
        OnPropertyChanged(nameof(SavedListHeight));
    }

    // ---- Lines -------------------------------------------------------------------

    private async Task ChangeQuantityAsync(CartItemModel? item, int delta)
    {
        if (item is null) return;

        var quantity = item.Quantity + delta;
        if (quantity < 1) return;

        string? failure = null;
        await RunAsync(async () =>
        {
            var (ok, error) = await _api.SetCartQuantityAsync(item.ProductId, quantity);
            if (!ok) failure = error ?? "Could not change that quantity.";

            // Reload either way: the server is the authority on how much stock is left.
            await ReloadAsync();
        }, "Could not change that quantity.");

        if (failure != null) await AlertAsync("Cart", failure);
    }

    private async Task SaveForLaterAsync(CartItemModel? item)
    {
        if (item is null) return;

        string? failure = null;
        await RunAsync(async () =>
        {
            if (!await _api.SaveForLaterAsync(item.ProductId))
                failure = "Could not save that item for later.";
            await ReloadAsync();
        }, "Could not save that item for later.");

        if (failure != null) await AlertAsync("Cart", failure);
    }

    private async Task RemoveAsync(CartItemModel? item)
    {
        if (item is null) return;
        if (!await ConfirmAsync("Remove item", $"Remove {item.Name} from your cart?", "Remove", "Keep"))
            return;

        string? failure = null;
        await RunAsync(async () =>
        {
            if (!await _api.RemoveFromCartAsync(item.ProductId))
                failure = "Could not remove that item.";
            await ReloadAsync();
        }, "Could not remove that item.");

        if (failure != null) await AlertAsync("Cart", failure);
    }

    // ---- Saved for later ---------------------------------------------------------

    private async Task MoveToCartAsync(SavedCartItemModel? item)
    {
        if (item is null) return;

        string? failure = null;
        await RunAsync(async () =>
        {
            var (ok, error) = await _api.MoveToCartAsync(item.ProductId);
            if (!ok) failure = error ?? "Could not move that item to your cart.";
            await ReloadAsync();
        }, "Could not move that item to your cart.");

        if (failure != null) await AlertAsync("Saved for later", failure);
    }

    private async Task RemoveSavedAsync(SavedCartItemModel? item)
    {
        if (item is null) return;
        if (!await ConfirmAsync("Remove item", $"Remove {item.Name} from your saved items?", "Remove", "Keep"))
            return;

        string? failure = null;
        await RunAsync(async () =>
        {
            if (!await _api.RemoveSavedAsync(item.ProductId))
                failure = "Could not remove that saved item.";
            await ReloadAsync();
        }, "Could not remove that saved item.");

        if (failure != null) await AlertAsync("Saved for later", failure);
    }

    // ---- Coupon ------------------------------------------------------------------

    private async Task ApplyCouponAsync()
    {
        var code = CouponCode.Trim();
        if (code.Length == 0)
        {
            await AlertAsync("Coupon", "Enter a coupon code first.");
            return;
        }

        if (Items.Count == 0)
        {
            await AlertAsync("Coupon", "Add something to your cart before applying a code.");
            return;
        }

        string? failure = null;
        await RunAsync(async () =>
        {
            var result = await _api.ValidateCouponAsync(code, Subtotal);
            if (result is not { IsValid: true })
            {
                DropCoupon(null);
                failure = result?.Error ?? "That code could not be applied.";
                return;
            }

            AppliedCoupon = code;
            LastAppliedCoupon = code;
            DiscountAmount = result.DiscountAmount;
        }, "Could not check that coupon.");

        if (failure != null) await AlertAsync("Coupon", failure);
    }

    /// <summary>
    /// A coupon can stop applying when the cart changes (minimum spend, product scope), so
    /// it is checked again against the current subtotal after every reload.
    /// </summary>
    private async Task RevalidateCouponAsync()
    {
        var code = AppliedCoupon;
        if (string.IsNullOrWhiteSpace(code))
        {
            DiscountAmount = 0m;
            return;
        }

        if (Items.Count == 0)
        {
            DropCoupon(null);
            return;
        }

        var result = await _api.ValidateCouponAsync(code, Subtotal);
        if (result is { IsValid: true })
        {
            DiscountAmount = result.DiscountAmount;
            return;
        }

        DropCoupon(result?.Error ?? $"Coupon {code} no longer applies to this cart, so it was removed.");
    }

    private void DropCoupon(string? notice)
    {
        AppliedCoupon = null;
        LastAppliedCoupon = null;
        DiscountAmount = 0m;
        if (notice != null) ErrorMessage = notice;
    }
}
