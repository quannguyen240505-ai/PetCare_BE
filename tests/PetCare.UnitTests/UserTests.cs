using PetCare.API.Entities;
using PetCare.API.Enums;
using Xunit;

namespace PetCare.UnitTests;

public sealed class UserTests
{
    [Fact]
    public void NewUser_UsesSafeAccountDefaults()
    {
        // Arrange & Act
        var user = CreateUser();

        // Assert
        Assert.Equal(UserRole.Customer, user.Role);
        Assert.Equal(UserStatus.Active, user.Status);
        Assert.Equal(0, user.TokenVersion);
        Assert.False(user.MustChangePassword);
        Assert.Null(user.EmailVerifiedAt);
        Assert.Null(user.LastLoginAt);
    }

    [Fact]
    public void NewUsers_HaveIndependentEmptyNavigationCollections()
    {
        // Arrange & Act
        var user = CreateUser();
        var anotherUser = CreateUser();

        // Assert
        Assert.Empty(user.CreatedUsers);
        Assert.Empty(user.AccountTokens);
        Assert.Empty(user.AuditLogs);
        Assert.NotSame(user.CreatedUsers, anotherUser.CreatedUsers);
        Assert.NotSame(user.AccountTokens, anotherUser.AccountTokens);
        Assert.NotSame(user.AuditLogs, anotherUser.AuditLogs);
    }

    [Fact]
    public void NewUser_UsesCurrentUtcTimestamps()
    {
        // Arrange & Act
        var before = DateTime.UtcNow;
        var user = CreateUser();
        var after = DateTime.UtcNow;

        // Assert
        Assert.Equal(DateTimeKind.Utc, user.CreatedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, user.UpdatedAt.Kind);
        Assert.InRange(user.CreatedAt, before, after);
        Assert.InRange(user.UpdatedAt, before, after);
    }

    private static User CreateUser() => new()
    {
        Username = "customer",
        FullName = "Test Customer",
        Email = "customer@example.test",
        PhoneNumber = "0900000000"
    };
}
