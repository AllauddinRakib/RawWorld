namespace RawWorld.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RawWorld.API.DTOs;
using RawWorld.API.Services;

[ApiController, Route("api/categories")]
public class CategoryController(ICategoryService svc) : ControllerBase
{
    // Public browsing. The authorization fallback policy denies by default, so this
    // must opt out explicitly.
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await svc.GetAllAsync());

    [HttpPost, Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(CreateCategoryDto dto) =>
        Ok(await svc.CreateAsync(dto));

    [HttpPut("{id}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Update(int id, CreateCategoryDto dto) =>
        await svc.UpdateAsync(id, dto) ? Ok() : NotFound();

    [HttpDelete("{id}"), Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(int id) =>
        await svc.DeleteAsync(id) ? Ok() : NotFound();
}
