namespace RawWorld.API.Services;

using Microsoft.EntityFrameworkCore;
using RawWorld.API.Data;
using RawWorld.API.DTOs;
using RawWorld.API.Models;

public interface INotificationService
{
    Task<PagedResult<NotificationDto>> GetAsync(int userId, bool unreadOnly, int page, int pageSize);
    Task<int> GetUnreadCountAsync(int userId);
    Task<bool> MarkReadAsync(int userId, int id);
    Task MarkAllReadAsync(int userId);
    Task<bool> DeleteAsync(int userId, int id);

    /// <summary>
    /// Raises a notification for a user. Called by other services (order events, etc.),
    /// never from a request body -- <paramref name="userId"/> is always server-derived.
    /// </summary>
    Task CreateAsync(int userId, string title, string body, string type = "Order", int? orderId = null);
}

public class NotificationService(AppDbContext db) : INotificationService
{
    private const int DefaultPageSize = 30;

    public async Task<PagedResult<NotificationDto>> GetAsync(int userId, bool unreadOnly, int page, int pageSize)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? DefaultPageSize : pageSize;

        var q = OwnedBy(userId).AsNoTracking();
        if (unreadOnly) q = q.Where(n => !n.IsRead);

        var totalCount = await q.CountAsync();
        var items = await q
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Body, n.Type, n.OrderId, n.IsRead, n.CreatedAt))
            .ToListAsync();

        return new PagedResult<NotificationDto>(items, totalCount, page, pageSize);
    }

    public Task<int> GetUnreadCountAsync(int userId) =>
        OwnedBy(userId).CountAsync(n => !n.IsRead);

    public async Task<bool> MarkReadAsync(int userId, int id)
    {
        // id AND UserId in the same predicate: another user's notification is
        // indistinguishable from a missing one, so the caller gets 404, not 403.
        var notification = await OwnedBy(userId).FirstOrDefaultAsync(n => n.Id == id);
        if (notification == null) return false;

        notification.IsRead = true;
        await db.SaveChangesAsync();
        return true;
    }

    public Task MarkAllReadAsync(int userId) =>
        OwnedBy(userId)
            .Where(n => !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));

    public async Task<bool> DeleteAsync(int userId, int id)
    {
        var notification = await OwnedBy(userId).FirstOrDefaultAsync(n => n.Id == id);
        if (notification == null) return false;

        db.Notifications.Remove(notification);
        await db.SaveChangesAsync();
        return true;
    }

    public async Task CreateAsync(int userId, string title, string body,
        string type = "Order", int? orderId = null)
    {
        db.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = title,
            Body = body,
            Type = type,
            OrderId = orderId
        });

        // SaveChanges happens here on purpose: callers raise notifications as a
        // fire-and-forget side effect of work they have already committed, so they
        // must not have to remember a second save. The cost is that a notification
        // is written in its own transaction, separate from the event that caused it.
        await db.SaveChangesAsync();
    }

    private IQueryable<Notification> OwnedBy(int userId) =>
        db.Notifications.Where(n => n.UserId == userId);
}
