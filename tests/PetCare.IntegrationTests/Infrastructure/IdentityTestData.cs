using Microsoft.AspNetCore.Identity;
using PetCare.API.Entities;
using PetCare.API.Enums;

namespace PetCare.IntegrationTests.Infrastructure;

internal static class IdentityTestData
{
    public const string TestPassword = "TestPassword!42";
    public const string NewPassword = "NewPassword!42";

    public static User CreateUser(UserRole role = UserRole.Customer, string? username = null)
    {
        username ??= role.ToString().ToLowerInvariant();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = username,
            FullName = $"Test {role}",
            Email = $"{username}@example.test",
            PhoneNumber = "0900000000",
            Address = "Test address",
            AvatarUrl = "https://example.test/avatar.png",
            GoogleSubject = $"external-{username}",
            Role = role,
            EmailVerifiedAt = DateTime.UtcNow
        };

        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, TestPassword);
        return user;
    }
}
