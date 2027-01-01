using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetCare.API.Entities;
using PetCare.API.Enums;

namespace PetCare.API.Data.Configurations;

public sealed class StaffSkillConfiguration : IEntityTypeConfiguration<StaffSkill>
{
    public void Configure(EntityTypeBuilder<StaffSkill> builder)
    {
        builder.ToTable("StaffSkills", table =>
        {
            table.HasCheckConstraint(
                "CK_StaffSkills_SkillCode",
                "[SkillCode] COLLATE Latin1_General_100_BIN2 IN " +
                "('RECEPTION', 'BATHING', 'GROOMING', 'HYGIENE', 'DOG_CARE', 'CAT_CARE', 'CASHIER') " +
                "AND DATALENGTH([SkillCode]) = DATALENGTH(RTRIM([SkillCode]))");

            table.HasCheckConstraint(
                "CK_StaffSkills_DeactivationState",
                "([IsActive] = 1 AND [DeactivatedAt] IS NULL AND [DeactivatedByUserId] IS NULL) " +
                "OR ([IsActive] = 0 AND [DeactivatedAt] IS NOT NULL AND [DeactivatedByUserId] IS NOT NULL)");
        });

        builder.HasKey(skill => skill.Id);

        builder.Property(skill => skill.Id)
            .HasColumnType("uniqueidentifier")
            .ValueGeneratedOnAdd();

        builder.Property(skill => skill.StaffUserId)
            .HasColumnType("uniqueidentifier")
            .IsRequired();

        builder.Property(skill => skill.SkillCode)
            .HasConversion(
                value => value.ToCanonicalCode(),
                value => StaffSkillCodeExtensions.FromDatabaseCode(value))
            .HasMaxLength(30)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(skill => skill.IsActive)
            .HasColumnType("bit")
            .HasDefaultValue(true)
            .HasSentinel(true)
            .IsRequired();

        builder.Property(skill => skill.Notes)
            .HasMaxLength(500)
            .IsUnicode()
            .IsRequired(false);

        builder.Property(skill => skill.AssignedByUserId)
            .HasColumnType("uniqueidentifier")
            .IsRequired();

        builder.Property(skill => skill.AssignedAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired();

        builder.Property(skill => skill.DeactivatedByUserId)
            .HasColumnType("uniqueidentifier")
            .IsRequired(false);

        builder.Property(skill => skill.DeactivatedAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired(false);

        builder.Property(skill => skill.CreatedAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired();

        builder.Property(skill => skill.UpdatedAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired();

        builder.Property(skill => skill.RowVersion)
            .IsRowVersion()
            .IsRequired();

        // Không cho phép trùng kỹ năng đang hoạt động trên cùng nhân viên, đồng thời bảo toàn lịch sử kỹ năng đã vô hiệu hóa.
        builder.HasIndex(skill => new { skill.StaffUserId, skill.SkillCode })
            .IsUnique()
            .HasDatabaseName("UX_StaffSkills_StaffUserId_SkillCode_Active")
            .HasFilter("[IsActive] = 1");

        builder.HasIndex(skill => new { skill.SkillCode, skill.IsActive })
            .HasDatabaseName("IX_StaffSkills_SkillCode_IsActive");

        builder.HasIndex(skill => new { skill.StaffUserId, skill.IsActive })
            .HasDatabaseName("IX_StaffSkills_StaffUserId_IsActive");

        builder.HasOne(skill => skill.StaffUser)
            .WithMany(user => user.StaffSkills)
            .HasForeignKey(skill => skill.StaffUserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(skill => skill.AssignedByUser)
            .WithMany()
            .HasForeignKey(skill => skill.AssignedByUserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(skill => skill.DeactivatedByUser)
            .WithMany()
            .HasForeignKey(skill => skill.DeactivatedByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
