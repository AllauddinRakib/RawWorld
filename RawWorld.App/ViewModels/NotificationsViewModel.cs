namespace RawWorld.App.ViewModels;

using System.Collections.ObjectModel;
using System.Windows.Input;
using RawWorld.App.Models;
using RawWorld.App.Services;

public class NotificationsViewModel : BaseViewModel
{
    private const int PageSize = 30;

    private readonly ApiService _api;

    /// <summary>
    /// Paging state. The threshold command can fire while a refresh is still in flight,
    /// which would otherwise append the same page twice.
    /// </summary>
    private bool _isLoadingPage;
    private int _page;
    private int _totalCount;

    public NotificationsViewModel(ApiService api)
    {
        _api = api;
        LoadCommand = AsyncCommand(() => LoadPageAsync(1, reset: true));
        RefreshCommand = AsyncCommand(RefreshAsync);
        LoadMoreCommand = AsyncCommand(LoadMoreAsync);
        MarkAllReadCommand = AsyncCommand(MarkAllReadAsync);
        OpenCommand = AsyncCommand<NotificationModel>(OpenAsync);
        DeleteCommand = AsyncCommand<NotificationModel>(DeleteAsync);
    }

    public ObservableCollection<NotificationModel> Notifications { get; } = [];

    public ICommand LoadCommand { get; }
    public ICommand RefreshCommand { get; }
    public ICommand LoadMoreCommand { get; }
    public ICommand MarkAllReadCommand { get; }
    public ICommand OpenCommand { get; }
    public ICommand DeleteCommand { get; }

    private bool _isRefreshing;
    public bool IsRefreshing
    {
        get => _isRefreshing;
        set => SetProperty(ref _isRefreshing, value);
    }

    private bool _unreadOnly;
    public bool UnreadOnly
    {
        get => _unreadOnly;
        set
        {
            if (!SetProperty(ref _unreadOnly, value)) return;
            LoadCommand.Execute(null);
        }
    }

    private int _unreadCount;
    public int UnreadCount
    {
        get => _unreadCount;
        private set
        {
            if (!SetProperty(ref _unreadCount, value)) return;
            OnPropertyChanged(nameof(UnreadText));
            OnPropertyChanged(nameof(HasUnread));
        }
    }

    public bool HasUnread => UnreadCount > 0;
    public string UnreadText => UnreadCount switch
    {
        0 => "All caught up",
        1 => "1 unread",
        _ => $"{UnreadCount} unread"
    };

    private bool HasMore => Notifications.Count < _totalCount;

    private async Task RefreshAsync()
    {
        IsRefreshing = true;
        await LoadPageAsync(1, reset: true);
    }

    private async Task LoadMoreAsync()
    {
        if (_isLoadingPage || !HasMore) return;
        await LoadPageAsync(_page + 1, reset: false);
    }

    private async Task LoadPageAsync(int page, bool reset)
    {
        if (_isLoadingPage) return;
        _isLoadingPage = true;

        if (reset)
        {
            ErrorMessage = null;
            if (!IsRefreshing) IsBusy = true;
        }

        try
        {
            var result = await _api.GetNotificationsAsync(UnreadOnly, page, PageSize);
            if (result == null)
            {
                if (reset) Notifications.Clear();
                ErrorMessage = "We could not load your notifications. Please try again.";
                return;
            }

            if (reset) Notifications.Clear();
            foreach (var notification in result.Items) Notifications.Add(notification);

            _page = result.Page;
            _totalCount = result.TotalCount;

            UnreadCount = await _api.GetUnreadNotificationCountAsync();
        }
        catch (Exception)
        {
            ErrorMessage = "We could not load your notifications. Please try again.";
        }
        finally
        {
            _isLoadingPage = false;
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    private async Task OpenAsync(NotificationModel notification)
    {
        if (notification == null) return;

        if (notification.IsUnread && await _api.MarkNotificationReadAsync(notification.Id))
        {
            MarkReadLocally(notification);
            UnreadCount = await _api.GetUnreadNotificationCountAsync();
        }

        if (notification.OrderId is int orderId)
            await GoToAsync($"orderdetail?id={orderId}");
    }

    /// <summary>
    /// NotificationModel does not raise change notifications, so the row is swapped for a
    /// read copy (or dropped entirely while the unread filter is on).
    /// </summary>
    private void MarkReadLocally(NotificationModel notification)
    {
        var index = Notifications.IndexOf(notification);
        if (index < 0) return;

        if (UnreadOnly)
        {
            Notifications.RemoveAt(index);
            if (_totalCount > 0) _totalCount--;
            return;
        }

        Notifications[index] = new NotificationModel
        {
            Id = notification.Id,
            Title = notification.Title,
            Body = notification.Body,
            Type = notification.Type,
            OrderId = notification.OrderId,
            IsRead = true,
            CreatedAt = notification.CreatedAt
        };
    }

    private async Task MarkAllReadAsync()
    {
        if (!await _api.MarkAllNotificationsReadAsync())
        {
            ErrorMessage = "We could not mark your notifications as read.";
            return;
        }

        await LoadPageAsync(1, reset: true);
    }

    private async Task DeleteAsync(NotificationModel notification)
    {
        if (notification == null) return;

        var confirmed = await ConfirmAsync(
            "Delete notification", "Remove this notification?", "Delete", "Keep");
        if (!confirmed) return;

        if (!await _api.DeleteNotificationAsync(notification.Id))
        {
            ErrorMessage = "That notification could not be deleted.";
            return;
        }

        if (Notifications.Remove(notification) && _totalCount > 0) _totalCount--;
        UnreadCount = await _api.GetUnreadNotificationCountAsync();
    }
}
