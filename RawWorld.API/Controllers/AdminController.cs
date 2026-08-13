namespace RawWorld.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RawWorld.API.DTOs;
using RawWorld.API.Services;

[ApiController, Route("api/admin"), Authorize(Roles = "Admin")]
public class AdminController(IOrderService orderSvc, IAdminAnalyticsService analyticsSvc) : ApiControllerBase
{
    [HttpGet("orders")]
    public async Task<IActionResult> AllOrders() =>
        Ok(await orderSvc.GetAllOrdersAsync());

    [HttpPut("orders/{id}/status")]
    public async Task<IActionResult> UpdateStatus(int id, UpdateOrderStatusDto dto)
    {
        var (success, error) = await orderSvc.UpdateStatusAsync(id, dto.Status, dto.Note);
        return success ? NoContent() : BadRequest(error);
    }

    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard() =>
        Ok(await analyticsSvc.GetDashboardAsync());
}
