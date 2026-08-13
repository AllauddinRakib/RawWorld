namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

public class DealsViewModel : BaseViewModel
{
    private const int PageSize = 20;

    private readonly ApiService _api;

    private int _page;
    private int _totalCount;
    private bool _hasMore;

    public DealsViewModel(ApiService api)
    {
        _api = api;

        LoadCommand = AsyncCommand(LoadAsync);
        RefreshCommand = AsyncCommand(RefreshAsync);
        LoadMoreCommand = AsyncCommand(LoadMoreAsync);
        OpenProductCommand = AsyncCommand<int>(id => GoToAsync($"productdetail?id={id}"));
    }

    public ObservableCollection<ProductModel> Items { get; } = [];

    public ICommand LoadCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand LoadMoreCommand { get; }
    public ICommand OpenProductCommand { get; }

    private bool _isRefreshing;
    public bool IsRefreshing
    {
        get => _isRefreshing;
        set => SetProperty(ref _isRefreshing, value);
    }

    /// <summary>Guards the paging fetch so two appends can never overlap.</summary>
    private bool _isLoadingMore;
    public bool IsLoadingMore
    {
        get => _isLoadingMore;
        set => SetProperty(ref _isLoadingMore, value);
    }

    private string _countText = "";
    public string CountText
    {
        get => _countText;
        set => SetProperty(ref _countText, value);
    }

    private Task LoadAsync() => RunAsync(async () =>
    {
        var result = await FetchAsync(1);

        Items.Clear();
        foreach (var product in result?.Items ?? []) Items.Add(product);

        _page = 1;
        _totalCount = result?.TotalCount ?? 0;
        _hasMore = Items.Count > 0 && Items.Count < _totalCount;
        UpdateCountText();
    }, "Could not load today's deals. Pull down to try again.");

    private async Task RefreshAsync()
    {
        IsRefreshing = true;
        try
        {
            await LoadAsync();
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

            foreach (var product in result.Items) Items.Add(product);

            _page++;
            _totalCount = result.TotalCount;
            _hasMore = Items.Count < _totalCount;
            UpdateCountText();
        }
        finally
        {
            IsLoadingMore = false;
        }
    }

    private Task<PagedResult<ProductModel>?> FetchAsync(int page) =>
        _api.GetProductsAsync(onlyDeals: true, sort: "discount", page: page, pageSize: PageSize);

    private void UpdateCountText() => CountText = _totalCount switch
    {
        0 => "",
        1 => "1 deal",
        _ => $"{_totalCount} deals"
    };
}
