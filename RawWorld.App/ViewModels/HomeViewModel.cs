namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

public class HomeViewModel : BaseViewModel
{
    private const int RailSize = 10;

    private readonly ApiService _api;

    public HomeViewModel(ApiService api)
    {
        _api = api;

        LoadCommand = AsyncCommand(LoadAsync);
        RefreshCommand = AsyncCommand(RefreshAsync);
        OpenNotificationsCommand = AsyncCommand(() => GoToAsync("notifications"));
        OpenSearchCommand = AsyncCommand(OpenSearchAsync);
        OpenDealsCommand = AsyncCommand(() => GoToAsync("deals"));
        OpenCategoryCommand = AsyncCommand<int>(id => GoToAsync($"search?categoryId={id}"));
        OpenProductCommand = AsyncCommand<int>(id => GoToAsync($"productdetail?id={id}"));
    }

    public ObservableCollection<CategoryModel> Categories { get; } = [];
    public ObservableCollection<ProductModel> Deals { get; } = [];
    public ObservableCollection<ProductModel> RecentlyViewed { get; } = [];
    public ObservableCollection<ProductModel> TopRated { get; } = [];

    public ICommand LoadCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand OpenNotificationsCommand { get; }
    public ICommand OpenSearchCommand { get; }
    public ICommand OpenDealsCommand { get; }
    public ICommand OpenCategoryCommand { get; }
    public ICommand OpenProductCommand { get; }

    private string _searchText = "";
    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    private bool _isRefreshing;
    public bool IsRefreshing
    {
        get => _isRefreshing;
        set => SetProperty(ref _isRefreshing, value);
    }

    private int _unreadCount;
    public int UnreadCount
    {
        get => _unreadCount;
        set
        {
            if (!SetProperty(ref _unreadCount, value)) return;
            OnPropertyChanged(nameof(HasUnread));
            OnPropertyChanged(nameof(UnreadBadgeText));
        }
    }

    public bool HasUnread => UnreadCount > 0;
    public string UnreadBadgeText => UnreadCount > 99 ? "99+" : UnreadCount.ToString();

    /// <summary>Drives the whole "Recently viewed" section, which is hidden when empty.</summary>
    private bool _hasRecentlyViewed;
    public bool HasRecentlyViewed
    {
        get => _hasRecentlyViewed;
        set => SetProperty(ref _hasRecentlyViewed, value);
    }

    private Task LoadAsync() => RunAsync(async () =>
    {
        // Started together so the page has one round of loading rather than five.
        var categoriesTask = _api.GetCategoriesAsync();
        var dealsTask = _api.GetDealsAsync(RailSize);
        var recentTask = _api.GetRecentlyViewedAsync(RailSize);
        var topRatedTask = _api.GetProductsAsync(sort: "rating", pageSize: RailSize);
        var unreadTask = SessionService.IsLoggedIn
            ? _api.GetUnreadNotificationCountAsync()
            : Task.FromResult(0);

        await Task.WhenAll(categoriesTask, dealsTask, recentTask, topRatedTask, unreadTask);

        Fill(Categories, categoriesTask.Result);
        Fill(Deals, dealsTask.Result);

        // Requires auth: signed-out users get null back, which is "nothing to show"
        // rather than a failure worth reporting.
        Fill(RecentlyViewed, recentTask.Result);
        HasRecentlyViewed = RecentlyViewed.Count > 0;

        Fill(TopRated, topRatedTask.Result?.Items);
        UnreadCount = unreadTask.Result;
    }, "Could not load the store front. Pull down to try again.");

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

    private Task OpenSearchAsync()
    {
        var term = SearchText?.Trim();
        return string.IsNullOrEmpty(term)
            ? GoToAsync("search")
            : GoToAsync($"search?term={Uri.EscapeDataString(term)}");
    }

    private static void Fill<T>(ObservableCollection<T> target, IEnumerable<T>? items)
    {
        target.Clear();
        foreach (var item in items ?? []) target.Add(item);
    }
}
