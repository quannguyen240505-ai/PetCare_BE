using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetCare.API.Common;
using PetCare.API.DTOs.Users;
using PetCare.API.Services.Interfaces;

namespace PetCare.API.Controllers;

[ApiController]
[Authorize]
[Route("api/users")]
public sealed class UsersController(IAuthService authService) : ControllerBase
{
    [AllowWhenPasswordChangeRequired]
    [HttpGet("me")]
    public async Task<IActionResult> GetMe(CancellationToken cancellationToken)
    {
        var (userId, tokenVersion) = JwtClaims.GetRequiredSession(User);
        var result = await authService.GetCurrentUserAsync(userId, tokenVersion, cancellationToken);

        return Ok(ApiResponse<CurrentUserResponse>.Ok(result));
    }
}
