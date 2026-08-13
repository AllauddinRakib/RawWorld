namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

[QueryProperty(nameof(Term), "term")]
[QueryProperty(nameof(CategoryId), "categoryId")]
public class SearchViewModel : BaseViewModel
{
    private const int PageSize = 20;
    private const int SuggestionDelayMs = 250;
    private const int MinSuggestionLength = 2;

    private readonly ApiService _api;

    /// <summary>Cancelled on every keystroke so a slow reply cannot overwrite a newer one.</summary>
    private CancellationTokenSource? _suggestionCts;

    /// <summary>Set while the view model writes SearchText itself, so it does not suggest against its own edit.</summary>
    private bool _suppressSuggestions;

    private int _page;
    private int _totalCount;
    private bool _hasMore;

    /// <summary>Category from the navigation query, applied once the category list exists.</summary>
    private int _pendingCategoryId;

    private bool _isLoaded;

    public SearchViewModel(ApiService api)
    {
        _api = api;

        LoadCommand = AsyncCommand(LoadAsync);
        SearchCommand = AsyncCommand(SearchAsync);
        RefreshCommand = AsyncCommand(RefreshAsync);
        LoadMoreCommand = AsyncCommand(LoadMoreAsync);
        ApplyFiltersCommand = AsyncCommand(ApplyFiltersAsync);
        ClearFiltersCommand = AsyncCommand(ClearFiltersAsync);
        ToggleFiltersCommand = new Command(() => IsFilterVisible = !IsFilterVisible);
        OpenProductCommand = AsyncCommand<int>(id => GoToAsync($"productdetail?id={id}"));
        SuggestionCommand = AsyncCommand<SearchSuggestionModel?>(UseSuggestionAsync);
    }

    // ---- Navigation parameters -------------------------------------------------

    private string? _term;
    public string? Term
    {
        get => _term;
        set
        {
            _term = value;
            SetSearchTextQuietly(value ?? "");
        }
    }

    public int CategoryId
    {
        get => _pendingCategoryId;
        set => _pendingCategoryId = value;
    }

    // ---- Collections -----------------------------------------------------------

    public ObservableCollection<ProductModel> Results { get; } = [];
    public ObservableCollection<SearchSuggestionModel> Suggestions { get; } = [];
    public ObservableCollection<CategoryModel> Categories { get; } = [];

    public List<string> RatingOptions { get; } = ["Any", "4★ & up", "3★ & up"];

    public List<string> SortOptions { get; } =
        ["Newest", "Price: Low to High", "Price: High to Low", "Name", "Rating", "Biggest discount"];

    // ---- Commands --------------------------------------------------------------

    public ICommand LoadCommand { get; }
    public ICommand SearchCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand LoadMoreCommand { get; }
    public ICommand ApplyFiltersCommand { get; }
    public ICommand ClearFiltersCommand { get; }
    public ICommand ToggleFiltersCommand { get; }
    public ICommand OpenProductCommand { get; }
    public ICommand SuggestionCommand { get; }

    // ---- Bound state -----------------------------------------------------------

    private string _searchText = "";
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (!SetProperty(ref _searchText, value)) return;
            QueueSuggestions();
        }
    }

    private bool _hasSuggestions;
    public bool HasSuggestions
    {
        get => _hasSuggestions;
        set => SetProperty(ref _hasSuggestions, value);
    }

    private CategoryModel? _selectedCategory;
    public CategoryModel? SelectedCategory
    {
        get => _selectedCategory;
        set => SetProperty(ref _selectedCategory, value);
    }

    private string _minPriceText = "";
    public string MinPriceText
    {
        get => _minPriceText;
        set => SetProperty(ref _minPriceText, value);
    }

    private string _maxPriceText = "";
    public string MaxPriceText
    {
        get => _maxPriceText;
        set => SetProperty(ref _maxPriceText, value);
    }

    private int _selectedRatingIndex;
    public int SelectedRatingIndex
    {
        get => _selectedRatingIndex;
        set => SetProperty(ref _selectedRatingIndex, value);
    }

    private int _selectedSortIndex;
    public int SelectedSortIndex
    {
        get => _selectedSortIndex;
        set
        {
            if (!SetProperty(ref _selectedSortIndex, value)) return;
            if (_isLoaded) _ = SearchAsync();
        }
    }

    private bool _inStockOnly;
    public bool InStockOnly
    {
        get => _inStockOnly;
        set => SetProperty(ref _inStockOnly, value);
    }

    private bool _onOfferOnly;
    public bool OnOfferOnly
    {
        get => _onOfferOnly;
        set => SetProperty(ref _onOfferOnly, value);
    }

    private bool _isFilterVisible;
    public bool IsFilterVisible
    {
        get => _isFilterVisible;
        set
        {
            if (!SetProperty(ref _isFilterVisible, value)) return;
            OnPropertyChanged(nameof(FilterButtonText));
        }
    }

    public string FilterButtonText => IsFilterVisible ? "Hide filters" : "Filters";

    private string _resultCountText = "";
    public string ResultCountText
    {
        get => _resultCountText;
        set => SetProperty(ref _resultCountText, value);
    }

    private bool _isRefreshing;
    public bool IsRefreshing
    {
        get => _isRefreshing;
        set => SetProperty(ref _isRefreshing, value);
    }

    private bool _isLoadingMore;
    public bool IsLoadingMore
    {
        get => _isLoadingMore;
        set => SetProperty(ref _isLoadingMore, value);
    }

    // ---- Loading ---------------------------------------------------------------

    private async Task LoadAsync()
    {
        if (Categories.Count == 0) await LoadCategoriesAsync();
        ApplyPendingCategory();
        await SearchAsync();
        _isLoaded = true;
    }

    private async Task LoadCategoriesAsync()
    {
        var categories = await _api.GetCategoriesAsync();

        Categories.Clear();
        Categories.Add(AllCategories);
        foreach (var category in categories ?? []) Categories.Add(category);

        SelectedCategory ??= Categories[0];
    }

    private static CategoryModel AllCategories => new() { Id = 0, Name = "All categories" };

    private void ApplyPendingCategory()
    {
        if (_pendingCategoryId <= 0) return;

        var match = Categories.FirstOrDefault(c => c.Id == _pendingCategoryId);
        if (match is not null) SelectedCategory = match;

        // Applied once: a later manual choice must not be overwritten on re-appearance.
        _pendingCategoryId = 0;
    }

    private Task SearchAsync() => RunAsync(async () =>
    {
        HideSuggestions();

        var result = await FetchAsync(1);

        Results.Clear();
        foreach (var product in result?.Items ?? []) Results.Add(product);

        _page = 1;
        _totalCount = result?.TotalCount ?? 0;
        _hasMore = Results.Count > 0 && Results.Count < _totalCount;
        UpdateResultCount();
    }, "Could not run that search. Please try again.");

    private async Task RefreshAsync()
    {
        IsRefreshing = true;
        try
        {
            await SearchAsync();
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    private async Task LoadMoreAsync()
    {
        if (IsBusy || IsLoadingMore || !_hasMore) return;

        IsLoadingMore = true;
        try
        {
            var result = await FetchAsync(_page + 1);
            if (result is null || result.Items.Count == 0)
            {
                _hasMore = false;
                return;
            }

            foreach (var product in result.Items) Results.Add(product);

            _page++;
            _totalCount = result.TotalCount;
            _hasMore = Results.Count < _totalCount;
            UpdateResultCount();
        }
        finally
        {
            IsLoadingMore = false;
        }
    }

    private Task<PagedResult<ProductModel>?> FetchAsync(int page) => _api.GetProductsAsync(
        search: string.IsNullOrWhiteSpace(SearchText) ? null : SearchText.Trim(),
        categoryId: SelectedCategory is { Id: > 0 } category ? category.Id : null,
        minPrice: ParsePrice(MinPriceText),
        maxPrice: ParsePrice(MaxPriceText),
        minRating: SelectedRatingIndex switch { 1 => (double?)4, 2 => (double?)3, _ => null },
        onlyDeals: OnOfferOnly,
        inStockOnly: InStockOnly,
        sort: SortValue,
        page: page,
        pageSize: PageSize);

    private string? SortValue => SelectedSortIndex switch
    {
        1 => "price_asc",
        2 => "price_desc",
        3 => "name",
        4 => "rating",
        5 => "discount",
        _ => null
    };

    private void UpdateResultCount() => ResultCountText = _totalCount switch
    {
        0 => "",
        1 => "1 result",
        _ => $"{_totalCount} results"
    };

    // ---- Filters ---------------------------------------------------------------

    private async Task ApplyFiltersAsync()
    {
        IsFilterVisible = false;
        await SearchAsync();
    }

    private async Task ClearFiltersAsync()
    {
        SelectedCategory = Categories.Count > 0 ? Categories[0] : null;
        MinPriceText = "";
        MaxPriceText = "";
        SelectedRatingIndex = 0;
        InStockOnly = false;
        OnOfferOnly = false;
        IsFilterVisible = false;
        await SearchAsync();
    }

    // ---- Suggestions -----------------------------------------------------------

    private void QueueSuggestions()
    {
        _suggestionCts?.Cancel();

        if (_suppressSuggestions)
        {
            HideSuggestions();
            return;
        }

        var term = SearchText?.Trim() ?? "";
        if (term.Length < MinSuggestionLength)
        {
            HideSuggestions();
            return;
        }

        var cts = new CancellationTokenSource();
        _suggestionCts = cts;
        _ = ShowSuggestionsAsync(term, cts.Token);
    }

    private async Task ShowSuggestionsAsync(string term, CancellationToken token)
    {
        try
        {
            await Task.Delay(SuggestionDelayMs, token);

            var suggestions = await _api.GetSuggestionsAsync(term);

            // A newer keystroke has already superseded this reply.
            if (token.IsCancellationRequested) return;

            Suggestions.Clear();
            foreach (var suggestion in suggestions ?? []) Suggestions.Add(suggestion);
            HasSuggestions = Suggestions.Count > 0;
        }
        catch (OperationCanceledException)
        {
            // Superseded by a newer keystroke; nothing to show or report.
        }
    }

    private async Task UseSuggestionAsync(SearchSuggestionModel? suggestion)
    {
        if (suggestion is null) return;

        HideSuggestions();

        if (suggestion.Type == "Product" && suggestion.ProductId is int productId)
        {
            await GoToAsync($"productdetail?id={productId}");
            return;
        }

        if (suggestion.Type == "Category" && suggestion.CategoryId is int categoryId)
        {
            var match = Categories.FirstOrDefault(c => c.Id == categoryId);
            if (match is not null) SelectedCategory = match;

            // The category itself is now the filter, so the half-typed term goes away.
            SetSearchTextQuietly("");
            await SearchAsync();
            return;
        }

        SetSearchTextQuietly(suggestion.Text);
        await SearchAsync();
    }

    private void HideSuggestions()
    {
        Suggestions.Clear();
        HasSuggestions = false;
    }

    private void SetSearchTextQuietly(string value)
    {
        _suppressSuggestions = true;
        try
        {
            SearchText = value;
        }
        finally
        {
            _suppressSuggestions = false;
        }
    }

    /// <summary>Unparseable price input is treated as "no bound" rather than an error.</summary>
    private static decimal? ParsePrice(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;

        var trimmed = text.Trim().TrimStart('£');
        if (!decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.CurrentCulture, out var value) &&
            !decimal.TryParse(trimmed, NumberStyles.Number, CultureInfo.InvariantCulture, out value))
            return null;

        return value < 0 ? null : value;
    }
}
