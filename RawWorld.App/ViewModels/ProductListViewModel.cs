namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

public class ProductListViewModel : BaseViewModel
{
    private const int PageSize = 20;

    private readonly ApiService _api;

    /// <summary>Stand-in for "no category filter"; the API never returns id 0.</summary>
    private readonly CategoryModel _allCategories = new() { Id = 0, Name = "All categories" };

    /// <summary>Guards every page fetch so a pull-to-refresh and a scroll-to-end cannot interleave.</summary>
    private bool _loading;

    /// <summary>Suppresses reloads while the pickers are being populated for the first time.</summary>
    private bool _suspendReload = true;

    private int _page;
    private int _statusToken;

    public ObservableCollection<ProductModel> Products { get; } = [];
    public ObservableCollection<CategoryModel> Categories { get; } = [];

    public ObservableCollection<string> SortOptions { get; } =
        ["Newest", "Price: Low to High", "Price: High to Low", "Name", "Rating"];

    public ICommand LoadCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand LoadMoreCommand { get; }
    public ICommand AddToCartCommand { get; }
    public ICommand ViewDetailsCommand { get; }
    public ICommand FiltersCommand { get; }

    public ProductListViewModel(ApiService api)
    {
        _api = api;
        Categories.Add(_allCategories);
        _selectedCategory = _allCategories;

        LoadCommand = AsyncCommand(InitAsync);
        RefreshCommand = AsyncCommand(RefreshAsync);
        LoadMoreCommand = AsyncCommand(LoadMoreAsync);
        AddToCartCommand = AsyncCommand<int>(AddToCartAsync);
        ViewDetailsCommand = AsyncCommand<int>(id => GoToAsync($"productdetail?id={id}"));
        FiltersCommand = AsyncCommand(OpenFiltersAsync);
    }

    // ---- Filters ---------------------------------------------------------------

    private CategoryModel? _selectedCategory;
    public CategoryModel? SelectedCategory
    {
        get => _selectedCategory;
        set { if (SetProperty(ref _selectedCategory, value)) Reload(); }
    }

    private string _selectedSort = "Newest";
    public string SelectedSort
    {
        get => _selectedSort;
        set { if (SetProperty(ref _selectedSort, value)) Reload(); }
    }

    private int? CategoryId => SelectedCategory is { Id: > 0 } category ? category.Id : null;

    private string? SortKey => SelectedSort switch
    {
        "Price: Low to High" => "price_asc",
        "Price: High to Low" => "price_desc",
        "Name" => "name",
        "Rating" => "rating",
        _ => null
    };

    private void Reload()
    {
        if (_suspendReload) return;
        _ = LoadFirstPageAsync();
    }

    // ---- Paging state ----------------------------------------------------------

    private int _totalCount;
    public int TotalCount
    {
        get => _totalCount;
        private set { if (SetProperty(ref _totalCount, value)) OnPropertyChanged(nameof(ResultsText)); }
    }

    public string ResultsText => TotalCount switch
    {
        0 => "",
        1 => "1 product",
        _ => $"{TotalCount} products"
    };

    private bool _hasMore;
    public bool HasMore
    {
        get => _hasMore;
        private set => SetProperty(ref _hasMore, value);
    }

    private bool _isLoadingMore;
    public bool IsLoadingMore
    {
        get => _isLoadingMore;
        private set => SetProperty(ref _isLoadingMore, value);
    }

    private bool _isRefreshing;
    public bool IsRefreshing
    {
        get => _isRefreshing;
        set => SetProperty(ref _isRefreshing, value);
    }

    // ---- Transient confirmation banner ------------------------------------------

    private string? _statusMessage;
    public string? StatusMessage
    {
        get => _statusMessage;
        private set { if (SetProperty(ref _statusMessage, value)) OnPropertyChanged(nameof(HasStatus)); }
    }

    public bool HasStatus => !string.IsNullOrWhiteSpace(StatusMessage);

    private async Task ShowStatusAsync(string message)
    {
        var token = ++_statusToken;
        StatusMessage = message;
        await Task.Delay(2000);
        if (_statusToken == token) StatusMessage = null;
    }

    // ---- Loading ---------------------------------------------------------------

    private async Task InitAsync()
    {
        if (Categories.Count <= 1) await LoadCategoriesAsync();
        _suspendReload = false;
        if (Products.Count == 0) await LoadFirstPageAsync();
    }

    private async Task LoadCategoriesAsync()
    {
        var categories = await _api.GetCategoriesAsync();
        if (categories is null) return; // the grid still works without the filter

        Categories.Clear();
        Categories.Add(_allCategories);
        foreach (var category in categories) Categories.Add(category);

        // Re-point the selection at the rebuilt "all" entry without triggering a reload.
        _selectedCategory = _allCategories;
        OnPropertyChanged(nameof(SelectedCategory));
    }

    private async Task RefreshAsync()
    {
        IsRefreshing = true;
        await LoadFirstPageAsync();
    }

    private async Task LoadFirstPageAsync()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            await RunAsync(async () =>
            {
                var result = await _api.GetProductsAsync(
                    categoryId: CategoryId, sort: SortKey, page: 1, pageSize: PageSize);

                Products.Clear();
                if (result is null)
                {
                    _page = 0;
                    TotalCount = 0;
                    HasMore = false;
                    ErrorMessage = "Could not load products. Pull down to try again.";
                    return;
                }

                _page = 1;
                foreach (var product in result.Items) Products.Add(product);
                TotalCount = result.TotalCount;
                HasMore = result.Items.Count > 0 && Products.Count < result.TotalCount;
            }, "Could not load products.");
        }
        finally
        {
            _loading = false;
            IsRefreshing = false;
        }
    }

    private async Task LoadMoreAsync()
    {
        if (_loading || !HasMore) return;
        _loading = true;
        IsLoadingMore = true;
        try
        {
            var result = await _api.GetProductsAsync(
                categoryId: CategoryId, sort: SortKey, page: _page + 1, pageSize: PageSize);

            if (result is null)
            {
                ErrorMessage = "Could not load more products.";
                return;
            }

            if (result.Items.Count == 0)
            {
                HasMore = false;
                return;
            }

            _page++;
            foreach (var product in result.Items) Products.Add(product);
            TotalCount = result.TotalCount;
            HasMore = Products.Count < result.TotalCount;
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            _loading = false;
            IsLoadingMore = false;
        }
    }

    // ---- Actions ---------------------------------------------------------------

    private async Task AddToCartAsync(int productId)
    {
        var (ok, error) = await _api.AddToCartAsync(productId);
        if (!ok)
        {
            await AlertAsync("Cart", error ?? "Could not add that to your cart.");
            return;
        }

        _ = ShowStatusAsync("Added to cart");
    }

    private Task OpenFiltersAsync() =>
        CategoryId is { } categoryId
            ? GoToAsync($"search?categoryId={categoryId}")
            : GoToAsync("search");
}
