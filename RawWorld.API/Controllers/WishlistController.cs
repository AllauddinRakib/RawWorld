namespace RawWorld.API.Controllers;

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RawWorld.API.Services;

[ApiController, Route("api/wishlist"), Authorize]
public class WishlistController(IWishlistService svc) : ControllerBase
{
    private int UserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Get() => Ok(await svc.GetAsync(UserId));

    [HttpPost("{productId}")]
    public async Task<IActionResult> Add(int productId)
    {
        await svc.AddAsync(UserId, productId);
        return Ok();
    }

    [HttpDelete("{productId}")]
    public async Task<IActionResult> Remove(int productId)
    {
        await svc.RemoveAsync(UserId, productId);
        return Ok();
    }
}
