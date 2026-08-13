namespace RawWorld.API.Controllers;

using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Shared base for controllers that act on behalf of the signed-in user.
///
/// The subject claim is guaranteed to be present and numeric before a request
/// reaches here: the JWT bearer <c>OnTokenValidated</c> hook in Program.cs rejects
/// any token whose NameIdentifier is missing or unparseable, so this cannot be
/// reached with a malformed principal.
/// </summary>
public abstract class ApiControllerBase : ControllerBase
{
    protected int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    protected bool IsAdmin => User.IsInRole("Admin");
}
