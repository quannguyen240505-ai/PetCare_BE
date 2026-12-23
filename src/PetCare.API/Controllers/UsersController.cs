using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetCare.API.Common;
using PetCare.API.DTOs.Users;
using PetCare.API.Services.Interfaces;
using PetCare.API.Services.Implementations;

namespace PetCare.API.Controllers;

[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController(IAuthService authService, AccountService accounts) : ControllerBase
{
    [HttpPut("me")]
    public async Task<IActionResult> UpdateMe(UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var (id, version) = JwtClaims.GetRequiredSession(User);
        return Ok(ApiResponse<CurrentUserResponse>.Ok(await accounts.UpdateProfileAsync(id, version, request, cancellationToken)));
    }

    [AllowWhenPasswordChangeRequired]
    [HttpGet("me")]
    public async Task<IActionResult> GetMe(CancellationToken cancellationToken)
    {
        var (userId, tokenVersion) = JwtClaims.GetRequiredSession(User);
        var result = await authService.GetCurrentUserAsync(userId, tokenVersion, cancellationToken);

        return Ok(ApiResponse<CurrentUserResponse>.Ok(result));
    }
}
