using PetCare.API.Entities;
using Xunit;

namespace PetCare.UnitTests;

public sealed class AuditLogTests
{
    [Fact]
    public void NewAuditLog_AllowsSystemActorAndUsesUtcTimestamp()
    {
        // Arrange & Act
        var auditLog = new AuditLog
        {
            Action = "USER_CREATED",
            EntityType = nameof(User),
            EntityId = Guid.NewGuid()
        };

        // Assert
        Assert.Null(auditLog.ActorUserId);
        Assert.Null(auditLog.ActorUser);
        Assert.Equal(DateTimeKind.Utc, auditLog.CreatedAt.Kind);
    }
}
