namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

/// <summary>
/// Three-step checkout: delivery address, payment method, review and place.
///
/// SECURITY: payment here is simulated -- there is no payment provider behind it and the
/// API has no payment endpoint. The card number and CVV therefore live only in these
/// fields for the duration of the flow: they are never persisted, never logged and never
/// sent to the API (<see cref="ApiService.PlaceOrderAsync"/> is given only the address and
/// the coupon code). They are overwritten with empty strings the moment the order is
/// placed, and only the last four digits are ever displayed.
/// </summary>
public class CheckoutViewModel : BaseViewModel
{
    private const string CardMethod = "Card";
    private const string BkashMethod = "bKash";
    private const string NagadMethod = "Nagad";

    // Palette values from Resources/Styles/AppTheme.xaml (Brand / BrandLight / MutedLight):
    // the step indicator colours are computed here because a Color cannot be chosen in XAML
    // without a converter.
    private const string ActiveStepColor = "#2E7D32";
    private const string DoneStepColor = "#4CAF50";
    private const string IdleStepColor = "#6E6E6E";

    private readonly ApiService _api;

    public ObservableCollection<CartItemModel> Items { get; } = [];
    public ObservableCollection<AddressModel> Addresses { get; } = [];

    public ICommand LoadCommand { get; }
    public ICommand NextCommand { get; }
    public ICommand BackCommand { get; }
    public ICommand AddAddressCommand { get; }
    public ICommand SelectPaymentCommand { get; }
    public ICommand PlaceOrderCommand { get; }

    public CheckoutViewModel(ApiService api)
    {
        _api = api;

        LoadCommand = AsyncCommand(() => RunAsync(ReloadAsync, "Could not load your checkout details."));
        NextCommand = new Command(GoNext);
        BackCommand = new Command(GoBack);
        AddAddressCommand = AsyncCommand(() => GoToAsync("addressedit"));
        SelectPaymentCommand = new Command<string>(method =>
        {
            if (!string.IsNullOrEmpty(method)) PaymentMethod = method;
        });
        PlaceOrderCommand = AsyncCommand(PlaceOrderAsync);
    }

    // ---- Steps -------------------------------------------------------------------

    private int _currentStep = 1;
    public int CurrentStep
    {
        get => _currentStep;
        private set
        {
            if (!SetProperty(ref _currentStep, value)) return;
            OnPropertyChanged(nameof(IsStep1));
            OnPropertyChanged(nameof(IsStep2));
            OnPropertyChanged(nameof(IsStep3));
            OnPropertyChanged(nameof(CanGoBack));
            OnPropertyChanged(nameof(CanGoNext));
            OnPropertyChanged(nameof(Step1Color));
            OnPropertyChanged(nameof(Step2Color));
            OnPropertyChanged(nameof(Step3Color));
        }
    }

    public bool IsStep1 => CurrentStep == 1;
    public bool IsStep2 => CurrentStep == 2;
    public bool IsStep3 => CurrentStep == 3;
    public bool CanGoBack => CurrentStep > 1;
    public bool CanGoNext => CurrentStep < 3;

    public string Step1Color => StepColor(1);
    public string Step2Color => StepColor(2);
    public string Step3Color => StepColor(3);

    private string StepColor(int step) =>
        CurrentStep == step ? ActiveStepColor : CurrentStep > step ? DoneStepColor : IdleStepColor;

    private void GoNext()
    {
        ErrorMessage = null;

        if (CurrentStep == 1 && !ValidateAddressStep()) return;
        if (CurrentStep == 2 && !ValidatePaymentStep()) return;

        if (CurrentStep < 3) CurrentStep++;
        RaiseReview();
    }

    private void GoBack()
    {
        ErrorMessage = null;
        if (CurrentStep > 1) CurrentStep--;
    }

    // ---- Step 1: delivery address -------------------------------------------------

    private AddressModel? _selectedAddress;
    public AddressModel? SelectedAddress
    {
        get => _selectedAddress;
        set
        {
            if (!SetProperty(ref _selectedAddress, value)) return;
            RaiseReview();
        }
    }

    private bool _useOneOffAddress;
    public bool UseOneOffAddress
    {
        get => _useOneOffAddress;
        set
        {
            if (!SetProperty(ref _useOneOffAddress, value)) return;
            OnPropertyChanged(nameof(ShowAddressList));
            RaiseReview();
        }
    }

    private string _oneOffAddress = "";
    public string OneOffAddress
    {
        get => _oneOffAddress;
        set
        {
            if (!SetProperty(ref _oneOffAddress, value)) return;
            RaiseReview();
        }
    }

    public bool ShowAddressList => !UseOneOffAddress;
    public bool HasAddresses => Addresses.Count > 0;

    public string DeliveryAddressText
    {
        get
        {
            if (UseOneOffAddress)
            {
                var typed = OneOffAddress.Trim();
                return typed.Length > 0 ? typed : "No address entered yet";
            }

            return SelectedAddress?.SingleLine is { Length: > 0 } line ? line : "No address selected yet";
        }
    }

    private bool ValidateAddressStep()
    {
        if (UseOneOffAddress)
        {
            if (OneOffAddress.Trim().Length < 5)
            {
                ErrorMessage = "Type the delivery address — at least 5 characters.";
                return false;
            }
            return true;
        }

        if (SelectedAddress is null)
        {
            ErrorMessage = "Choose a delivery address, or switch on the one-off address.";
            return false;
        }

        return true;
    }

    // ---- Step 2: payment ----------------------------------------------------------

    private string _paymentMethod = CardMethod;
    public string PaymentMethod
    {
        get => _paymentMethod;
        set
        {
            if (!SetProperty(ref _paymentMethod, value)) return;
            OnPropertyChanged(nameof(IsCardSelected));
            OnPropertyChanged(nameof(IsMobileSelected));
            OnPropertyChanged(nameof(CardMark));
            OnPropertyChanged(nameof(BkashMark));
            OnPropertyChanged(nameof(NagadMark));
            OnPropertyChanged(nameof(MobileNumberLabel));
            RaiseReview();
        }
    }

    public bool IsCardSelected => PaymentMethod == CardMethod;
    public bool IsMobileSelected => !IsCardSelected;

    public string CardMark => IsCardSelected ? "◉" : "○";
    public string BkashMark => PaymentMethod == BkashMethod ? "◉" : "○";
    public string NagadMark => PaymentMethod == NagadMethod ? "◉" : "○";
    public string MobileNumberLabel => $"{PaymentMethod} mobile number";

    // Held in memory only, for the length of this flow. See the class summary.
    private string _cardNumber = "";
    public string CardNumber
    {
        get => _cardNumber;
        set
        {
            if (!SetProperty(ref _cardNumber, value)) return;
            RaiseReview();
        }
    }

    private string _cardExpiry = "";
    public string CardExpiry
    {
        get => _cardExpiry;
        set => SetProperty(ref _cardExpiry, value);
    }

    private string _cardCvv = "";
    public string CardCvv
    {
        get => _cardCvv;
        set => SetProperty(ref _cardCvv, value);
    }

    private string _cardName = "";
    public string CardName
    {
        get => _cardName;
        set => SetProperty(ref _cardName, value);
    }

    private string _mobileNumber = "";
    public string MobileNumber
    {
        get => _mobileNumber;
        set
        {
            if (!SetProperty(ref _mobileNumber, value)) return;
            RaiseReview();
        }
    }

    /// <summary>Never more than the last four digits, whichever method is in use.</summary>
    public string PaymentSummary
    {
        get
        {
            var source = IsCardSelected ? CardNumber : MobileNumber;
            var digits = new string(source.Where(char.IsAsciiDigit).ToArray());
            return digits.Length >= 4 ? $"{PaymentMethod} ending {digits[^4..]}" : PaymentMethod;
        }
    }

    private bool ValidatePaymentStep()
    {
        if (IsCardSelected)
        {
            var number = CardNumber.Replace(" ", "").Replace("-", "");
            if (number.Length is < 13 or > 19 || !number.All(char.IsAsciiDigit))
            {
                ErrorMessage = "Enter a card number of 13 to 19 digits.";
                return false;
            }

            if (!PassesLuhn(number))
            {
                ErrorMessage = "That card number does not look right. Check the digits.";
                return false;
            }

            if (!IsExpiryValid(CardExpiry))
            {
                ErrorMessage = "Enter the expiry as MM/YY, and check that it has not passed.";
                return false;
            }

            var cvv = CardCvv.Trim();
            if (cvv.Length is < 3 or > 4 || !cvv.All(char.IsAsciiDigit))
            {
                ErrorMessage = "Enter the 3 or 4 digit security code.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(CardName))
            {
                ErrorMessage = "Enter the name printed on the card.";
                return false;
            }

            return true;
        }

        var mobile = MobileNumber.Replace(" ", "").Replace("-", "");
        if (mobile.Length != 11 || !mobile.All(char.IsAsciiDigit))
        {
            ErrorMessage = $"Enter the 11 digit {PaymentMethod} number.";
            return false;
        }

        return true;
    }

    /// <summary>The Luhn checksum every card number satisfies: doubled every second digit from the right, digits summed, total divisible by ten.</summary>
    private static bool PassesLuhn(string digits)
    {
        var sum = 0;
        var doubling = false;

        for (var i = digits.Length - 1; i >= 0; i--)
        {
            var value = digits[i] - '0';
            if (doubling)
            {
                value *= 2;
                if (value > 9) value -= 9;
            }

            sum += value;
            doubling = !doubling;
        }

        return sum % 10 == 0;
    }

    private static bool IsExpiryValid(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.Length != 5 || trimmed[2] != '/') return false;

        var monthPart = trimmed[..2];
        var yearPart = trimmed[3..];
        if (!monthPart.All(char.IsAsciiDigit) || !yearPart.All(char.IsAsciiDigit)) return false;

        var month = int.Parse(monthPart);
        var year = int.Parse(yearPart);
        if (month is < 1 or > 12) return false;

        // Cards stay valid to the end of the printed month.
        var lastDay = new DateTime(2000 + year, month, DateTime.DaysInMonth(2000 + year, month));
        return lastDay >= DateTime.Today;
    }

    /// <summary>Overwrites the simulated card details so they do not outlive the order.</summary>
    private void ClearCardDetails()
    {
        CardNumber = "";
        CardExpiry = "";
        CardCvv = "";
        CardName = "";
        MobileNumber = "";
    }

    // ---- Totals -------------------------------------------------------------------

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

    /// <summary>The review lines sit inside a ScrollView, so the list is sized to fit rather than scrolled itself.</summary>
    public double LinesHeight => Items.Count * 76;

    private string? _appliedCoupon;
    public string? AppliedCoupon
    {
        get => _appliedCoupon;
        private set
        {
            if (!SetProperty(ref _appliedCoupon, value)) return;
            OnPropertyChanged(nameof(DiscountLabel));
        }
    }

    public string DiscountLabel =>
        string.IsNullOrWhiteSpace(AppliedCoupon) ? "Discount" : $"Discount ({AppliedCoupon})";

    private string? _couponNotice;
    public string? CouponNotice
    {
        get => _couponNotice;
        private set
        {
            if (!SetProperty(ref _couponNotice, value)) return;
            OnPropertyChanged(nameof(HasCouponNotice));
        }
    }

    public bool HasCouponNotice => !string.IsNullOrWhiteSpace(CouponNotice);

    // ---- Loading ------------------------------------------------------------------

    private async Task ReloadAsync()
    {
        var cart = await _api.GetCartAsync();
        Items.Clear();
        foreach (var item in cart ?? []) Items.Add(item);

        var addresses = await _api.GetAddressesAsync();
        Addresses.Clear();
        foreach (var address in addresses ?? []) Addresses.Add(address);

        // Selection must point at an instance in the collection for the list to show it,
        // so a reload re-picks the matching address rather than keeping the stale object.
        var previousId = SelectedAddress?.Id;
        SelectedAddress = Addresses.FirstOrDefault(a => a.Id == previousId)
            ?? Addresses.FirstOrDefault(a => a.IsDefault)
            ?? Addresses.FirstOrDefault();

        OnPropertyChanged(nameof(HasAddresses));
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
        OnPropertyChanged(nameof(LinesHeight));
    }

    private void RaiseReview()
    {
        OnPropertyChanged(nameof(DeliveryAddressText));
        OnPropertyChanged(nameof(PaymentSummary));
    }

    /// <summary>
    /// The cart's coupon is validated again against the live subtotal rather than passed
    /// through navigation, so a code that stopped applying is dropped before it can reach
    /// the order.
    /// </summary>
    private async Task RevalidateCouponAsync()
    {
        var code = CartViewModel.LastAppliedCoupon;
        AppliedCoupon = null;
        DiscountAmount = 0m;
        CouponNotice = null;

        if (string.IsNullOrWhiteSpace(code) || Items.Count == 0) return;

        var result = await _api.ValidateCouponAsync(code, Subtotal);
        if (result is { IsValid: true })
        {
            AppliedCoupon = code;
            DiscountAmount = result.DiscountAmount;
            return;
        }

        CartViewModel.LastAppliedCoupon = null;
        CouponNotice = result?.Error ?? $"Coupon {code} no longer applies, so it has been removed.";
    }

    // ---- Placing the order --------------------------------------------------------

    private async Task PlaceOrderAsync()
    {
        ErrorMessage = null;

        if (Items.Count == 0)
        {
            ErrorMessage = "Your cart is empty.";
            return;
        }

        if (!ValidateAddressStep())
        {
            CurrentStep = 1;
            return;
        }

        if (!ValidatePaymentStep())
        {
            CurrentStep = 2;
            return;
        }

        OrderModel? placed = null;
        string? failure = null;

        await RunAsync(async () =>
        {
            var oneOff = UseOneOffAddress ? OneOffAddress.Trim() : null;
            var addressId = UseOneOffAddress ? null : SelectedAddress?.Id;

            // Only the address and the coupon travel to the API: it has no payment
            // endpoint and must never learn the card details.
            var (order, error) = await _api.PlaceOrderAsync(oneOff, addressId, AppliedCoupon);
            placed = order;
            failure = error;

            // Stock or the coupon may have moved under us, so refresh what we show.
            if (order is null) await ReloadAsync();
        }, "Could not place your order. Please try again.");

        if (placed is null)
        {
            ErrorMessage = failure ?? ErrorMessage ?? "Could not place your order. Please try again.";
            return;
        }

        ClearCardDetails();
        CartViewModel.LastAppliedCoupon = null;

        await AlertAsync("Order placed", $"Thank you! Your order #{placed.Id} has been placed.");
        await GoToAsync("//orders");
    }
}
