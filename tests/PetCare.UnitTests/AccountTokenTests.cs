using PetCare.API.Entities;
using PetCare.API.Enums;
using Xunit;

namespace PetCare.UnitTests;

public sealed class AccountTokenTests
{
    [Fact]
    public void NewAccountToken_HasInitialLifecycleStateAndUtcTimestamp()
    {
        // Arrange & Act
        var token = new AccountToken
        {
            UserId = Guid.NewGuid(),
            TokenHash = "sample-token-hash",
            TokenType = AccountTokenType.EmailVerification,
            ExpiresAt = DateTime.UtcNow.AddMinutes(15)
        };

        // Assert
        Assert.Null(token.UsedAt);
        Assert.Null(token.RevokedAt);
        Assert.Equal(DateTimeKind.Utc, token.CreatedAt.Kind);
    }
}
