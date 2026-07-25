namespace RawWorld.API.Controllers;

using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RawWorld.API.DTOs;
using RawWorld.API.Services;

[ApiController, Route("api/products")]
public class ProductController(IProductService svc, IReviewService reviewSvc) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search, [FromQuery] int? categoryId,
        [FromQuery] decimal? minPrice, [FromQuery] decimal? maxPrice,
        [FromQuery] string? sort, [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        Ok(await svc.GetAllAsync(search, categoryId, minPrice, maxPrice, sort, page, pageSize));

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var p = await svc.GetByIdAsync(id);
        return p == null ? NotFound() : Ok(p);
    }

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(CreateProductDto dto) =>
        Ok(await svc.CreateAsync(dto));

    [HttpPut("{id}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, CreateProductDto dto) =>
        await svc.UpdateAsync(id, dto) ? Ok() : NotFound();

    [HttpDelete("{id}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id) =>
        await svc.DeleteAsync(id) ? Ok() : NotFound();

    [HttpGet("{id}/reviews")]
    public async Task<IActionResult> GetReviews(int id) =>
        Ok(await reviewSvc.GetForProductAsync(id));

    [HttpPost("{id}/reviews"), Authorize]
    public async Task<IActionResult> AddReview(int id, CreateReviewDto dto)
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var userName = User.FindFirstValue(ClaimTypes.Name) ?? "Anonymous";
        var (success, error) = await reviewSvc.AddReviewAsync(userId, userName, id, dto);
        return success ? Ok() : BadRequest(error);
    }
}
