using Microsoft.AspNetCore.Identity;
using PetCare.API.Common;
using PetCare.API.Entities;
using Xunit;

namespace PetCare.UnitTests;

public sealed class PasswordSecurityTests
{
    [Fact]
    public void PasswordHasher_CreatesSaltedHashesAndVerifiesPassword()
    {
        var user = new User
        {
            Username = "customer",
            FullName = "Test Customer",
            Email = "customer@example.test",
            PhoneNumber = "0900000000"
        };
        const string password = "TestPassword!42";
        var hasher = new PasswordHasher<User>();

        var firstHash = hasher.HashPassword(user, password);
        var secondHash = hasher.HashPassword(user, password);

        Assert.NotEqual(password, firstHash);
        Assert.NotEqual(firstHash, secondHash);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, firstHash, password));
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, secondHash, password));
        Assert.Equal(PasswordVerificationResult.Failed, hasher.VerifyHashedPassword(user, firstHash, "WrongPassword!42"));
    }

    [Theory]
    [InlineData("Abcdef1!", true)]
    [InlineData("Abcd1!", false)]
    [InlineData("abcdef1!", false)]
    [InlineData("ABCDEF1!", false)]
    [InlineData("Abcdefg!", false)]
    [InlineData("Abcdefg1", false)]
    [InlineData("Abcdef1 ", false)]
    public void PasswordPolicy_EnforcesRequiredPasswordRules(string password, bool expected)
    {
        Assert.Equal(expected, PasswordPolicy.IsValid(password));
    }
}
