namespace RawWorld.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RawWorld.API.DTOs;
using RawWorld.API.Services;

[ApiController, Route("api/profile"), Authorize]
public class ProfileController(IProfileService svc) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get() =>
        await svc.GetAsync(UserId) is { } profile ? Ok(profile) : NotFound();

    /// <summary>Updates the display fields. Email, role and password are not writable here.</summary>
    [HttpPut]
    public async Task<IActionResult> Update(UpdateProfileDto dto) =>
        await svc.UpdateAsync(UserId, dto) ? NoContent() : NotFound();
}
