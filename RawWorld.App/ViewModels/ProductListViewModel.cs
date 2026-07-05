namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

public class ProductListViewModel : BaseViewModel
{
    private readonly ApiService _api;
    public ObservableCollection<ProductModel> Products { get; } = [];
    public ObservableCollection<string> CategoryFilters { get; } = ["All"];
    public ObservableCollection<string> SortOptions { get; } =
        ["Newest", "Price: Low to High", "Price: High to Low", "Name"];

    public ICommand LoadCommand { get; }
    public ICommand SearchCommand { get; }
    public ICommand AddToCartCommand { get; }
    public ICommand ViewDetailsCommand { get; }

    public string SearchText { get; set; } = "";

    private string _selectedCategory = "All";
    public string SelectedCategory
    {
        get => _selectedCategory;
        set { _selectedCategory = value; OnPropertyChanged(); _ = Load(); }
    }

    private string _selectedSort = "Newest";
    public string SelectedSort
    {
        get => _selectedSort;
        set { _selectedSort = value; OnPropertyChanged(); _ = Load(); }
    }

    private readonly Dictionary<string, int> _categoryIds = new();

    public ProductListViewModel(ApiService api)
    {
        _api = api;
        LoadCommand = new Command(async () => await Init());
        SearchCommand = new Command(async () => await Load());
        AddToCartCommand = new Command<int>(async id => await AddToCart(id));
        ViewDetailsCommand = new Command<int>(async id =>
            await Shell.Current.GoToAsync($"productdetail?id={id}"));
    }

    private async Task Init()
    {
        await LoadCategories();
        await Load();
    }

    private async Task LoadCategories()
    {
        try
        {
            var cats = await _api.GetCategoriesAsync();
            CategoryFilters.Clear();
            CategoryFilters.Add("All");
            _categoryIds.Clear();
            foreach (var c in cats ?? [])
            {
                CategoryFilters.Add(c.Name);
                _categoryIds[c.Name] = c.Id;
            }
        }
        catch { /* categories are a nice-to-have filter; ignore failures */ }
    }

    private async Task Load()
    {
        IsBusy = true;
        try
        {
            int? categoryId = SelectedCategory != "All" && _categoryIds.TryGetValue(SelectedCategory, out var id)
                ? id : null;
            string? sort = SelectedSort switch
            {
                "Price: Low to High" => "price_asc",
                "Price: High to Low" => "price_desc",
                "Name" => "name",
                _ => null
            };

            var result = await _api.GetProductsAsync(SearchText, categoryId, sort: sort);
            Products.Clear();
            foreach (var p in result?.Items ?? []) Products.Add(p);
        }
        catch (Exception ex)
        {
            await Shell.Current.DisplayAlert("Error", ex.Message, "OK");
        }
        IsBusy = false;
    }

    private async Task AddToCart(int productId)
    {
        await _api.AddToCartAsync(productId);
        await Shell.Current.DisplayAlert("Cart", "Item added to cart!", "OK");
    }
}
