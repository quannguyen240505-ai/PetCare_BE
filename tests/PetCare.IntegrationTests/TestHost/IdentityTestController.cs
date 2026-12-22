using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetCare.API.Enums;

namespace PetCare.IntegrationTests.TestHost;

[ApiController]
[Route("__tests/identity")]
public sealed class IdentityTestController : ControllerBase
{
    [Authorize]
    [HttpGet("protected")]
    public IActionResult Protected() => Ok();

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpGet("admin")]
    public IActionResult Admin() => Ok();

    [Authorize(Policy = "StaffOrManager")]
    [HttpGet("staff")]
    public IActionResult Staff() => Ok();

    [Authorize(Roles = nameof(UserRole.Staff))]
    [HttpGet("staff-only")]
    public IActionResult StaffOnly() => Ok();
}
