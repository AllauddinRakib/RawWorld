namespace RawWorld.API.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RawWorld.API.DTOs;
using RawWorld.API.Services;

[ApiController, Route("api/addresses"), Authorize]
public class AddressController(IAddressService svc) : ApiControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll() => Ok(await svc.GetAllAsync(UserId));

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id) =>
        await svc.GetByIdAsync(UserId, id) is { } address ? Ok(address) : NotFound();

    [HttpPost]
    public async Task<IActionResult> Create(SaveAddressDto dto)
    {
        var address = await svc.CreateAsync(UserId, dto);
        return address == null
            ? Conflict($"An address book holds at most {IAddressService.MaxAddressesPerUser} addresses.")
            : CreatedAtAction(nameof(GetById), new { id = address.Id }, address);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(int id, SaveAddressDto dto) =>
        await svc.UpdateAsync(UserId, id, dto) ? NoContent() : NotFound();

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(int id) =>
        await svc.DeleteAsync(UserId, id) ? NoContent() : NotFound();

    [HttpPost("{id}/default")]
    public async Task<IActionResult> SetDefault(int id) =>
        await svc.SetDefaultAsync(UserId, id) ? NoContent() : NotFound();
}
