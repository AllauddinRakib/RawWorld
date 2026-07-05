namespace RawWorld.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RawWorld.API.DTOs;
using RawWorld.API.Services;

[ApiController, Route("api/coupons")]
public class CouponController(ICouponService svc) : ControllerBase
{
    [HttpGet, Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAll() => Ok(await svc.GetAllAsync());

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(CreateCouponDto dto) =>
        Ok(await svc.CreateAsync(dto));

    [HttpDelete("{id}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id) =>
        await svc.DeleteAsync(id) ? Ok() : NotFound();

    [HttpPost("validate"), Authorize]
    public async Task<IActionResult> Validate(ValidateCouponDto dto) =>
        Ok(await svc.ValidateAsync(dto.Code, dto.Subtotal));
}
