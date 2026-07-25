namespace RawWorld.API.Controllers;

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RawWorld.API.DTOs;
using RawWorld.API.Services;

[ApiController, Route("api/orders"), Authorize]
public class OrderController(IOrderService svc) : ControllerBase
{
    private int UserId =>
        int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpPost]
    public async Task<IActionResult> PlaceOrder(PlaceOrderDto dto)
    {
        var result = await svc.PlaceOrderAsync(UserId, dto.Address, dto.CouponCode);
        return result.Order == null ? BadRequest(result.Error) : Ok(result.Order);
    }

    [HttpGet]
    public async Task<IActionResult> MyOrders() =>
        Ok(await svc.GetUserOrdersAsync(UserId));

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var order = await svc.GetByIdAsync(id, UserId, User.IsInRole("Admin"));
        return order == null ? NotFound() : Ok(order);
    }

    [HttpPost("{id}/cancel")]
    public async Task<IActionResult> Cancel(int id)
    {
        var (success, error) = await svc.CancelOrderAsync(id, UserId);
        return success ? Ok() : BadRequest(error);
    }
}
