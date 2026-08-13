namespace RawWorld.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RawWorld.API.Services;

[ApiController, Route("api/wishlist"), Authorize]
public class WishlistController(IWishlistService svc) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get() => Ok(await svc.GetAsync(UserId));

    [HttpPost("{productId}")]
    public async Task<IActionResult> Add(int productId) =>
        await svc.AddAsync(UserId, productId) == WishlistAddResult.Ok
            ? NoContent()
            : NotFound("That product is no longer available.");

    [HttpDelete("{productId}")]
    public async Task<IActionResult> Remove(int productId)
    {
        await svc.RemoveAsync(UserId, productId);
        return NoContent();
    }
}
