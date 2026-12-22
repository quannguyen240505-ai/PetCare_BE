using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetCare.API.Common;
using PetCare.API.DTOs.Auth;
using PetCare.API.Services.Interfaces;

namespace PetCare.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request, cancellationToken);
        return Ok(ApiResponse<LoginResponse>.Ok(result, "Login successful."));
    }

    [Authorize]
    [AllowWhenPasswordChangeRequired]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var (userId, tokenVersion) = JwtClaims.GetRequiredSession(User);
        await authService.ChangePasswordAsync(userId, tokenVersion, request, cancellationToken);

        return Ok(ApiResponse<object?>.Ok(null, "Password changed successfully. Please log in again."));
    }
}
