namespace RawWorld.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RawWorld.API.Services;

[ApiController, Route("api/notifications"), Authorize]
public class NotificationController(INotificationService svc) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(
        [FromQuery] bool unreadOnly = false,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 30) =>
        Ok(await svc.GetAsync(UserId, unreadOnly, page, pageSize));

    [HttpGet("unread-count")]
    public async Task<IActionResult> UnreadCount() =>
        Ok(new { count = await svc.GetUnreadCountAsync(UserId) });

    [HttpPost("{id}/read")]
    public async Task<IActionResult> MarkRead(int id) =>
        await svc.MarkReadAsync(UserId, id) ? NoContent() : NotFound();

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead()
    {
        await svc.MarkAllReadAsync(UserId);
        return NoContent();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id) =>
        await svc.DeleteAsync(UserId, id) ? NoContent() : NotFound();
}
