using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PetCare.API.Common;
using PetCare.API.DTOs.Auth;
using PetCare.API.DTOs.Users;
using PetCare.API.Services.Implementations;
using PetCare.API.Services.Interfaces;

namespace PetCare.API.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(IAuthService authService, AccountService accounts,
    PasswordResetQueue resetQueue) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("Authentication")]
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(request, cancellationToken);
        return Ok(ApiResponse<LoginResponse>.Ok(result, "Login successful."));
    }

    [AllowAnonymous]
    [EnableRateLimiting("Authentication")]
    [HttpPost("login/email")]
    public async Task<IActionResult> LoginWithEmail(EmailLoginRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<LoginResponse>.Ok(await authService.LoginWithEmailAsync(request, cancellationToken)));

    [AllowAnonymous]
    [EnableRateLimiting("Authentication")]
    [HttpPost("register")]
    public async Task<IActionResult> Register(CreateAccountRequest request, CancellationToken cancellationToken)
    {
        await accounts.RegisterAsync(request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<object?>.Ok(null, "Verification email sent."));
    }

    [AllowAnonymous]
    [EnableRateLimiting("Authentication")]
    [HttpPost("resend-verification")]
    public async Task<IActionResult> ResendVerification(EmailLoginRequest request, CancellationToken cancellationToken)
    {
        await accounts.ResendVerificationAsync(request, cancellationToken);
        return Ok(ApiResponse<object?>.Ok(null, "Verification email sent."));
    }

    [AllowAnonymous]
    [EnableRateLimiting("Authentication")]
    [HttpPost("verify-email")]
    public async Task<IActionResult> VerifyEmail(VerifyAccountEmailRequest request, CancellationToken cancellationToken)
    {
        await accounts.VerifyEmailAsync(request, cancellationToken);
        return Ok(ApiResponse<object?>.Ok(null, "Email verified."));
    }

    [AllowAnonymous]
    [EnableRateLimiting("Authentication")]
    [HttpPost("login/google")]
    public async Task<IActionResult> LoginWithGoogle(GoogleLoginRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<LoginResponse>.Ok(await authService.LoginWithGoogleAsync(request, cancellationToken)));

    [AllowAnonymous]
    [EnableRateLimiting("Authentication")]
    [HttpPost("forgot-password")]
    public IActionResult ForgotPassword(AccountEmailRequest request)
    {
        resetQueue.Request(request.Email);
        return Accepted(ApiResponse<object?>.Ok(null, "Request accepted. If the account is eligible, check your inbox for a reset code."));
    }

    [AllowAnonymous]
    [EnableRateLimiting("Authentication")]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await accounts.ResetPasswordAsync(request, cancellationToken);
        return Ok(ApiResponse<object?>.Ok(null, "Password reset. Please log in again."));
    }

    [Authorize]
    [EnableRateLimiting("Authentication")]
    [AllowWhenPasswordChangeRequired]
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        var (userId, tokenVersion) = JwtClaims.GetRequiredSession(User);
        await authService.ChangePasswordAsync(userId, tokenVersion, request, cancellationToken);

        return Ok(ApiResponse<object?>.Ok(null, "Password changed successfully. Please log in again."));
    }
}
