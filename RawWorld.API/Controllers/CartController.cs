namespace RawWorld.API.Controllers;

using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RawWorld.API.Services;

[ApiController, Route("api/cart"), Authorize]
public class CartController(ICartService svc) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get() => Ok(await svc.GetCartAsync(UserId));

    /// <summary>Adds units to the cart line, on top of whatever is already there.</summary>
    [HttpPost("{productId}")]
    public async Task<IActionResult> Add(int productId,
        [FromQuery, Range(1, ICartService.MaxQuantityPerProduct)] int qty = 1) =>
        Result(await svc.AddAsync(UserId, productId, qty));

    /// <summary>Sets the cart line to an exact quantity (used by the quantity stepper).</summary>
    [HttpPut("{productId}")]
    public async Task<IActionResult> SetQuantity(int productId,
        [FromQuery, Range(1, ICartService.MaxQuantityPerProduct)] int qty) =>
        Result(await svc.SetQuantityAsync(UserId, productId, qty));

    [HttpDelete("{productId}")]
    public async Task<IActionResult> Remove(int productId)
    {
        await svc.RemoveAsync(UserId, productId);
        return NoContent();
    }

    [HttpDelete]
    public async Task<IActionResult> Clear()
    {
        await svc.ClearAsync(UserId);
        return NoContent();
    }

    [HttpGet("saved")]
    public async Task<IActionResult> GetSaved() => Ok(await svc.GetSavedAsync(UserId));

    [HttpPost("{productId}/save-for-later")]
    public async Task<IActionResult> SaveForLater(int productId) =>
        await svc.SaveForLaterAsync(UserId, productId) ? NoContent() : NotFound();

    [HttpPost("saved/{productId}/move-to-cart")]
    public async Task<IActionResult> MoveToCart(int productId) =>
        Result(await svc.MoveToCartAsync(UserId, productId));

    [HttpDelete("saved/{productId}")]
    public async Task<IActionResult> RemoveSaved(int productId)
    {
        await svc.RemoveSavedAsync(UserId, productId);
        return NoContent();
    }

    private IActionResult Result(CartUpdateResult result) => result switch
    {
        CartUpdateResult.Ok => Ok(),
        CartUpdateResult.ProductUnavailable => NotFound("That product is no longer available."),
        CartUpdateResult.NotEnoughStock => Conflict("There is not enough stock for that quantity."),
        _ => BadRequest($"Quantity must be between 1 and {ICartService.MaxQuantityPerProduct}.")
    };
}
