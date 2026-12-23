using PetCare.API.Entities;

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
    DateTime? EmailVerifiedAt)
{
    public static CurrentUserResponse FromUser(User user) => new(
        user.Id, user.Username, user.FullName, user.Email, user.PhoneNumber,
        user.Address, user.AvatarUrl, user.Role.ToString(), user.Status.ToString(),
        user.MustChangePassword, user.EmailVerifiedAt);
}
