using System.ComponentModel.DataAnnotations;

namespace PetCare.API.DTOs.Users;

public class UpdateProfileRequest
{
    [Required, StringLength(100)]
    public string FullName { get; init; } = string.Empty;

    [Required, StringLength(15)]
    public string PhoneNumber { get; init; } = string.Empty;

    [StringLength(500)]
    public string? Address { get; init; }
}

public sealed class CreateAccountRequest : UpdateProfileRequest
{
    [Required, StringLength(50)]
    public string Username { get; init; } = string.Empty;

    [Required, StringLength(256), EmailAddress]
    public string Email { get; init; } = string.Empty;

    [Required, StringLength(128)]
    public string Password { get; init; } = string.Empty;
}

public sealed class AccountListRequest
{
    [StringLength(100)]
    public string? Search { get; init; }
    public string? Role { get; init; }
    public string? Status { get; init; }
    [Range(1, 1_000_000)]
    public int Page { get; init; } = 1;
    [Range(1, 50)]
    public int PageSize { get; init; } = 20;
}

public sealed class SetAccountStatusRequest
{
    [Required]
    public string Status { get; init; } = string.Empty;
}
