namespace RawWorld.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using RawWorld.API.DTOs;
using RawWorld.API.Services;

[ApiController, Route("api/coupons")]
public class CouponController(ICouponService svc) : ApiControllerBase
{
    [HttpGet, Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetAll() => Ok(await svc.GetAllAsync());

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(CreateCouponDto dto)
    {
        var (outcome, coupon) = await svc.CreateAsync(dto);
        return outcome == CouponCreateOutcome.CodeTaken
            ? Conflict("A coupon with that code already exists.")
            : Ok(coupon);
    }

    [HttpDelete("{id}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id) =>
        await svc.DeleteAsync(id) ? Ok() : NotFound();

    // The reply distinguishes an unknown code from an expired or exhausted one, so
    // it confirms which codes exist. Throttled to keep that from being enumerable.
    [HttpPost("validate"), Authorize, EnableRateLimiting("sensitive")]
    public async Task<IActionResult> Validate(ValidateCouponDto dto) =>
        Ok(await svc.ValidateAsync(dto.Code, dto.Subtotal));
}
