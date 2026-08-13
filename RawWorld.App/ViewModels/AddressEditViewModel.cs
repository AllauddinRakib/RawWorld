namespace RawWorld.App.ViewModels;

using System.Windows.Input;
using RawWorld.App.Services;

[QueryProperty(nameof(Id), "id")]
public class AddressEditViewModel : BaseViewModel
{
    private readonly ApiService _api;

    /// <summary>The page reloads on every appearance; this keeps typed input from being wiped.</summary>
    private bool _loaded;

    public AddressEditViewModel(ApiService api)
    {
        _api = api;
        LoadCommand = AsyncCommand(LoadAsync);
        SaveCommand = AsyncCommand(SaveAsync);
        CancelCommand = AsyncCommand(() => GoToAsync(".."));
    }

    public ICommand LoadCommand { get; }
    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }

    private int _id;
    public int Id
    {
        get => _id;
        set
        {
            if (!SetProperty(ref _id, value)) return;
            OnPropertyChanged(nameof(PageTitle));
            OnPropertyChanged(nameof(SaveButtonText));
        }
    }

    public string PageTitle => Id > 0 ? "Edit address" : "Add address";
    public string SaveButtonText => Id > 0 ? "Save changes" : "Add address";

    private string _label = "";
    public string Label
    {
        get => _label;
        set => SetProperty(ref _label, value);
    }

    private string _recipientName = "";
    public string RecipientName
    {
        get => _recipientName;
        set => SetProperty(ref _recipientName, value);
    }

    private string _line1 = "";
    public string Line1
    {
        get => _line1;
        set => SetProperty(ref _line1, value);
    }

    private string _line2 = "";
    public string Line2
    {
        get => _line2;
        set => SetProperty(ref _line2, value);
    }

    private string _city = "";
    public string City
    {
        get => _city;
        set => SetProperty(ref _city, value);
    }

    private string _postcode = "";
    public string Postcode
    {
        get => _postcode;
        set => SetProperty(ref _postcode, value);
    }

    private string _country = "";
    public string Country
    {
        get => _country;
        set => SetProperty(ref _country, value);
    }

    private string _phoneNumber = "";
    public string PhoneNumber
    {
        get => _phoneNumber;
        set => SetProperty(ref _phoneNumber, value);
    }

    private bool _isDefault;
    public bool IsDefault
    {
        get => _isDefault;
        set => SetProperty(ref _isDefault, value);
    }

    private async Task LoadAsync()
    {
        if (_loaded) return;
        _loaded = true;

        OnPropertyChanged(nameof(PageTitle));
        OnPropertyChanged(nameof(SaveButtonText));

        if (Id <= 0) return;

        await RunAsync(async () =>
        {
            // There is no typed single-address getter on ApiService, and the list is
            // already scoped to this user, so pick the entry out of it.
            var addresses = await _api.GetAddressesAsync();
            var address = addresses?.FirstOrDefault(a => a.Id == Id);
            if (address == null)
            {
                ErrorMessage = "That address could not be loaded. Please go back and try again.";
                return;
            }

            Label = address.Label;
            RecipientName = address.RecipientName;
            Line1 = address.Line1;
            Line2 = address.Line2 ?? "";
            City = address.City;
            Postcode = address.Postcode;
            Country = address.Country;
            PhoneNumber = address.PhoneNumber ?? "";
            IsDefault = address.IsDefault;
        }, "That address could not be loaded. Please go back and try again.");
    }

    private async Task SaveAsync()
    {
        var missing = FirstMissingField();
        if (missing != null)
        {
            ErrorMessage = $"{missing} is required.";
            return;
        }

        await RunAsync(async () =>
        {
            // Property names must match the API's SaveAddressDto exactly.
            var body = new
            {
                label = Label.Trim(),
                recipientName = RecipientName.Trim(),
                line1 = Line1.Trim(),
                line2 = Blank(Line2),
                city = City.Trim(),
                postcode = Postcode.Trim(),
                country = Country.Trim(),
                phoneNumber = Blank(PhoneNumber),
                isDefault = IsDefault
            };

            var (ok, error) = Id > 0
                ? await _api.UpdateAddressAsync(Id, body)
                : await _api.CreateAddressAsync(body);

            if (!ok)
            {
                ErrorMessage = error ?? "We could not save this address. Please try again.";
                return;
            }

            await GoToAsync("..");
        }, "We could not save this address. Please try again.");
    }

    private string? FirstMissingField() =>
        string.IsNullOrWhiteSpace(Label) ? "Label"
        : string.IsNullOrWhiteSpace(RecipientName) ? "Recipient name"
        : string.IsNullOrWhiteSpace(Line1) ? "Address line 1"
        : string.IsNullOrWhiteSpace(City) ? "City"
        : string.IsNullOrWhiteSpace(Postcode) ? "Postcode"
        : string.IsNullOrWhiteSpace(Country) ? "Country"
        : null;

    private static string? Blank(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
