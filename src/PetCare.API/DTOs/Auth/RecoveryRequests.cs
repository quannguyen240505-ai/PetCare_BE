using System.ComponentModel.DataAnnotations;

namespace PetCare.API.DTOs.Auth;

public sealed class ResetPasswordRequest : AccountEmailRequest
{
    [Required, RegularExpression(@"\A[0-9]{6}\z", ErrorMessage = "Enter a six-digit code.")]
    public string Token { get; init; } = string.Empty;

    [Required, StringLength(128)]
    public string NewPassword { get; init; } = string.Empty;

    [Required, StringLength(128)]
    public string ConfirmPassword { get; init; } = string.Empty;
}

public sealed class GoogleLoginRequest
{
    [Required, StringLength(8192)]
    public string IdToken { get; init; } = string.Empty;
}
