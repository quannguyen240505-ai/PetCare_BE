using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PetCare.API.Entities;
using PetCare.API.Enums;

namespace PetCare.API.Data.Configurations;

public sealed class StaffScheduleConfiguration : IEntityTypeConfiguration<StaffSchedule>
{
    public void Configure(EntityTypeBuilder<StaffSchedule> builder)
    {
        builder.ToTable("StaffSchedules", table =>
        {
            table.HasCheckConstraint(
                "CK_StaffSchedules_ShiftType",
                "[ShiftType] COLLATE Latin1_General_100_BIN2 IN " +
                "('MORNING', 'AFTERNOON', 'NIGHT', 'CUSTOM', 'DAY_OFF') " +
                "AND DATALENGTH([ShiftType]) = DATALENGTH(RTRIM([ShiftType]))");

            table.HasCheckConstraint(
                "CK_StaffSchedules_Status",
                "[Status] COLLATE Latin1_General_100_BIN2 IN ('SCHEDULED', 'CANCELLED') " +
                "AND DATALENGTH([Status]) = DATALENGTH(RTRIM([Status]))");

            table.HasCheckConstraint(
                "CK_StaffSchedules_TimeRange",
                "[EndTimeUtc] > [StartTimeUtc]");

            table.HasCheckConstraint(
                "CK_StaffSchedules_BreakRange",
                "([BreakStartUtc] IS NULL AND [BreakEndUtc] IS NULL) " +
                "OR ([BreakStartUtc] IS NOT NULL AND [BreakEndUtc] IS NOT NULL " +
                "AND [ShiftType] <> 'DAY_OFF' " +
                "AND [BreakStartUtc] > [StartTimeUtc] " +
                "AND [BreakEndUtc] > [BreakStartUtc] " +
                "AND [BreakEndUtc] < [EndTimeUtc])");

            table.HasCheckConstraint(
                "CK_StaffSchedules_CancellationState",
                "([Status] = 'SCHEDULED' AND [CancelledAt] IS NULL AND [CancelledByUserId] IS NULL) " +
                "OR ([Status] = 'CANCELLED' AND [CancelledAt] IS NOT NULL AND [CancelledByUserId] IS NOT NULL)");
        });

        builder.HasKey(schedule => schedule.Id);

        builder.Property(schedule => schedule.Id)
            .HasColumnType("uniqueidentifier")
            .ValueGeneratedOnAdd();

        builder.Property(schedule => schedule.StaffUserId)
            .HasColumnType("uniqueidentifier")
            .IsRequired();

        builder.Property(schedule => schedule.ShiftType)
            .HasConversion(
                value => value.ToCanonicalCode(),
                value => StaffShiftTypeExtensions.FromDatabaseCode(value))
            .HasMaxLength(20)
            .IsUnicode(false)
            .IsRequired();

        builder.Property(schedule => schedule.Status)
            .HasConversion(
                value => value.ToCanonicalCode(),
                value => StaffScheduleStatusExtensions.FromDatabaseCode(value))
            .HasMaxLength(20)
            .IsUnicode(false)
            .HasDefaultValue(StaffScheduleStatus.Scheduled)
            .HasSentinel(StaffScheduleStatus.Scheduled)
            .IsRequired();

        builder.Property(schedule => schedule.StartTimeUtc)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired();

        builder.Property(schedule => schedule.EndTimeUtc)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired();

        builder.Property(schedule => schedule.BreakStartUtc)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired(false);

        builder.Property(schedule => schedule.BreakEndUtc)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired(false);

        builder.Property(schedule => schedule.Notes)
            .HasMaxLength(500)
            .IsUnicode()
            .IsRequired(false);

        builder.Property(schedule => schedule.CreatedByUserId)
            .HasColumnType("uniqueidentifier")
            .IsRequired();

        builder.Property(schedule => schedule.UpdatedByUserId)
            .HasColumnType("uniqueidentifier")
            .IsRequired(false);

        builder.Property(schedule => schedule.CancelledByUserId)
            .HasColumnType("uniqueidentifier")
            .IsRequired(false);

        builder.Property(schedule => schedule.CancelledAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired(false);

        builder.Property(schedule => schedule.CancellationReason)
            .HasMaxLength(500)
            .IsUnicode()
            .IsRequired(false);

        builder.Property(schedule => schedule.CreatedAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired();

        builder.Property(schedule => schedule.UpdatedAt)
            .HasColumnType("datetime2")
            .HasConversion<UtcDateTimeConverter>()
            .IsRequired();

        builder.Property(schedule => schedule.RowVersion)
            .IsRowVersion()
            .IsRequired();

        // Tối ưu kiểm tra chồng lấn [StartTimeUtc, EndTimeUtc) và truy vấn năng lực sẵn sàng cho FR-08.
        builder.HasIndex(schedule => new { schedule.StaffUserId, schedule.StartTimeUtc, schedule.EndTimeUtc })
            .HasDatabaseName("IX_StaffSchedules_StaffUserId_StartTimeUtc_EndTimeUtc_Active")
            .HasFilter("[Status] = 'SCHEDULED'");

        builder.HasIndex(schedule => new { schedule.StaffUserId, schedule.Status, schedule.StartTimeUtc })
            .HasDatabaseName("IX_StaffSchedules_StaffUserId_Status_StartTimeUtc");

        builder.HasIndex(schedule => new { schedule.StartTimeUtc, schedule.EndTimeUtc })
            .HasDatabaseName("IX_StaffSchedules_StartTimeUtc_EndTimeUtc_Active")
            .HasFilter("[Status] = 'SCHEDULED'");

        builder.HasOne(schedule => schedule.StaffUser)
            .WithMany(user => user.StaffSchedules)
            .HasForeignKey(schedule => schedule.StaffUserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(schedule => schedule.CreatedByUser)
            .WithMany()
            .HasForeignKey(schedule => schedule.CreatedByUserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(schedule => schedule.UpdatedByUser)
            .WithMany()
            .HasForeignKey(schedule => schedule.UpdatedByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);

        builder.HasOne(schedule => schedule.CancelledByUser)
            .WithMany()
            .HasForeignKey(schedule => schedule.CancelledByUserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.NoAction);
    }
}
