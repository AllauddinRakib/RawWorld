namespace RawWorld.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RawWorld.API.DTOs;
using RawWorld.API.Services;

[ApiController, Route("api/orders"), Authorize]
public class OrderController(IOrderService svc) : ApiControllerBase
{
    [HttpPost]
    public async Task<IActionResult> PlaceOrder(PlaceOrderDto dto)
    {
        var result = await svc.PlaceOrderAsync(UserId, dto);
        return result.Order == null ? BadRequest(result.Error) : Ok(result.Order);
    }

    [HttpGet]
    public async Task<IActionResult> MyOrders() =>
        Ok(await svc.GetUserOrdersAsync(UserId));

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var order = await svc.GetByIdAsync(id, UserId, IsAdmin);
        return order == null ? NotFound() : Ok(order);
    }

    [HttpPost("{id}/cancel")]
    public async Task<IActionResult> Cancel(int id)
    {
        var (success, error) = await svc.CancelOrderAsync(id, UserId);
        return success ? NoContent() : BadRequest(error);
    }

    /// <summary>Pushes a past order's lines back into the cart.</summary>
    [HttpPost("{id}/reorder")]
    public async Task<IActionResult> Reorder(int id)
    {
        var result = await svc.ReorderAsync(id, UserId);
        return result == null ? NotFound() : Ok(result);
    }
}
