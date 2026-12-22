namespace PetCare.API.DTOs.Users;

public sealed record CurrentUserResponse(
    Guid Id,
    string Username,
    string FullName,
    string Email,
    string PhoneNumber,
    string? Address,
    string? AvatarUrl,
    string Role,
    string Status,
    bool MustChangePassword,
    DateTime? EmailVerifiedAt);
