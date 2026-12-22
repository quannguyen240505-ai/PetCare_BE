using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetCare.API.Entities;

namespace PetCare.API.Data.Configurations;

public sealed class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");

        builder.HasKey(auditLog => auditLog.Id);

        builder.Property(auditLog => auditLog.Id)
            .HasColumnType("uniqueidentifier")
            .ValueGeneratedOnAdd();

        builder.Property(auditLog => auditLog.ActorUserId)
            .HasColumnType("uniqueidentifier")
            .IsRequired(false);

        builder.Property(auditLog => auditLog.Action)
            .HasMaxLength(50)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(auditLog => auditLog.EntityType)
            .HasMaxLength(50)
            .IsUnicode(false)
            .IsRequired();

        // EntityId là tham chiếu logic đến đối tượng nghiệp vụ.
        builder.Property(auditLog => auditLog.EntityId)
            .HasColumnType("uniqueidentifier")
            .IsRequired(false);

        builder.Property(auditLog => auditLog.OldValues)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(auditLog => auditLog.NewValues)
            .HasColumnType("nvarchar(max)")
            .IsRequired(false);

        builder.Property(auditLog => auditLog.Description)
            .HasMaxLength(1000)
            .IsUnicode()
            .IsRequired(false);

        builder.Property(auditLog => auditLog.CreatedAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired();

        builder.HasIndex(auditLog => new { auditLog.ActorUserId, auditLog.CreatedAt })
            .HasDatabaseName("IX_AuditLogs_ActorUserId_CreatedAt");

        builder.HasIndex(auditLog => new { auditLog.EntityType, auditLog.EntityId, auditLog.CreatedAt })
            .HasDatabaseName("IX_AuditLogs_EntityType_EntityId_CreatedAt");

        builder.HasIndex(auditLog => auditLog.CreatedAt)
            .HasDatabaseName("IX_AuditLogs_CreatedAt");

        builder.HasOne(auditLog => auditLog.ActorUser)
            .WithMany(user => user.AuditLogs)
            .HasForeignKey(auditLog => auditLog.ActorUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
