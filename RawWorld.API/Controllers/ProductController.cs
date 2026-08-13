namespace RawWorld.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RawWorld.API.DTOs;
using RawWorld.API.Services;

// Browsing the catalogue is public. The authorization fallback policy denies by
// default, so every anonymous action below opts out explicitly.
[ApiController, Route("api/products")]
public class ProductController(IProductService svc) : ApiControllerBase
{
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search, [FromQuery] int? categoryId,
        [FromQuery] decimal? minPrice, [FromQuery] decimal? maxPrice,
        [FromQuery] double? minRating, [FromQuery] bool onlyDeals = false,
        [FromQuery] bool inStockOnly = false, [FromQuery] string? sort = null,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 20) =>
        Ok(await svc.GetAllAsync(new ProductQuery(search, categoryId, minPrice, maxPrice,
            minRating, onlyDeals, inStockOnly, sort, page, pageSize)));

    [AllowAnonymous]
    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var p = await svc.GetByIdAsync(id);
        if (p == null) return NotFound();

        // Browsing history is only recorded for signed-in shoppers; anonymous
        // visitors are not tracked.
        if (User.Identity?.IsAuthenticated == true)
            await svc.RecordViewAsync(UserId, id);

        return Ok(p);
    }

    [AllowAnonymous]
    [HttpGet("deals")]
    public async Task<IActionResult> Deals([FromQuery] int take = 10) =>
        Ok(await svc.GetDealsAsync(take));

    [AllowAnonymous]
    [HttpGet("{id}/related")]
    public async Task<IActionResult> Related(int id, [FromQuery] int take = 8) =>
        Ok(await svc.GetRelatedAsync(id, take));

    [AllowAnonymous]
    [HttpGet("suggestions")]
    public async Task<IActionResult> Suggestions([FromQuery] string term, [FromQuery] int take = 8) =>
        Ok(await svc.GetSuggestionsAsync(term ?? "", take));

    [Authorize]
    [HttpGet("recently-viewed")]
    public async Task<IActionResult> RecentlyViewed([FromQuery] int take = 10) =>
        Ok(await svc.GetRecentlyViewedAsync(UserId, take));

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(CreateProductDto dto) =>
        Ok(await svc.CreateAsync(dto));

    [HttpPut("{id}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, CreateProductDto dto) =>
        await svc.UpdateAsync(id, dto) ? NoContent() : NotFound();

    [HttpDelete("{id}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id) =>
        await svc.DeleteAsync(id) ? NoContent() : NotFound();
}
