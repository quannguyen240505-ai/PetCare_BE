using System.ComponentModel.DataAnnotations;

namespace PetCare.API.DTOs.Auth;

public class AccountEmailRequest
{
    [Required, StringLength(256), EmailAddress]
    public string Email { get; init; } = string.Empty;
}

public class EmailLoginRequest : AccountEmailRequest
{
    [Required]
    public string Password { get; init; } = string.Empty;
}

public sealed class VerifyAccountEmailRequest : EmailLoginRequest
{
    [Required, RegularExpression(@"\A[0-9]{6}\z", ErrorMessage = "Enter a six-digit code.")]
    public string Token { get; init; } = string.Empty;
}
