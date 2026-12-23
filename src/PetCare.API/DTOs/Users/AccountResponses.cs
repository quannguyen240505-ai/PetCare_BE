using PetCare.API.Entities;

namespace PetCare.API.DTOs.Users;

public sealed record AccountSummary(
    Guid Id, string Username, string FullName, string Role, string Status,
    bool MustChangePassword, bool EmailVerified);

public sealed record AccountPage(IReadOnlyList<AccountSummary> Items, int Page, int PageSize, int Total);

public sealed record AccountDetails(
    Guid Id, string Username, string FullName, string Email, string PhoneNumber,
    string? Address, string Role, string Status, bool MustChangePassword, bool EmailVerified)
{
    public static AccountDetails FromUser(User user) => new(
        user.Id, user.Username, user.FullName, user.Email, user.PhoneNumber, user.Address,
        user.Role.ToString(), user.Status.ToString(), user.MustChangePassword, user.EmailVerifiedAt.HasValue);
}
