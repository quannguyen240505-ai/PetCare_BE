using PetCare.API.Common;
using PetCare.API.Entities;
using PetCare.API.Enums;
using Xunit;

namespace PetCare.UnitTests;

public sealed class StaffManagementDomainTests
{
    [Theory]
    [InlineData("RECEPTION", StaffSkillCode.Reception)]
    [InlineData("BATHING", StaffSkillCode.Bathing)]
    [InlineData("GROOMING", StaffSkillCode.Grooming)]
    [InlineData("HYGIENE", StaffSkillCode.Hygiene)]
    [InlineData("DOG_CARE", StaffSkillCode.DogCare)]
    [InlineData("CAT_CARE", StaffSkillCode.CatCare)]
    [InlineData("CASHIER", StaffSkillCode.Cashier)]
    [InlineData("  GROOMING  ", StaffSkillCode.Grooming)]
    public void StaffSkillCode_ParsesAndFormatsCanonicalValues(string input, StaffSkillCode expected)
    {
        Assert.True(StaffSkillCodeExtensions.TryParseCanonical(input, out var parsed));
        Assert.Equal(expected, parsed);
        Assert.Equal(input.Trim(), parsed.ToCanonicalCode());
        Assert.Equal(expected, StaffSkillCodeExtensions.FromDatabaseCode(input.Trim()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("grooming")]
    [InlineData("VETERINARY")]
    [InlineData("DOG CARE")]
    public void StaffSkillCode_RejectsInvalidValues(string? input)
    {
        Assert.False(StaffSkillCodeExtensions.TryParseCanonical(input, out _));
    }

    [Theory]
    [InlineData("MORNING", StaffShiftType.Morning)]
    [InlineData("AFTERNOON", StaffShiftType.Afternoon)]
    [InlineData("NIGHT", StaffShiftType.Night)]
    [InlineData("CUSTOM", StaffShiftType.Custom)]
    [InlineData("DAY_OFF", StaffShiftType.DayOff)]
    public void StaffShiftType_ParsesAndFormatsCanonicalValues(string input, StaffShiftType expected)
    {
        Assert.True(StaffShiftTypeExtensions.TryParseCanonical(input, out var parsed));
        Assert.Equal(expected, parsed);
        Assert.Equal(input, parsed.ToCanonicalCode());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("morning")]
    [InlineData("OVERTIME")]
    public void StaffShiftType_RejectsInvalidValues(string? input)
    {
        Assert.False(StaffShiftTypeExtensions.TryParseCanonical(input, out _));
    }

    [Theory]
    [InlineData("SCHEDULED", StaffScheduleStatus.Scheduled)]
    [InlineData("CANCELLED", StaffScheduleStatus.Cancelled)]
    public void StaffScheduleStatus_ParsesAndFormatsCanonicalValues(string input, StaffScheduleStatus expected)
    {
        Assert.True(StaffScheduleStatusExtensions.TryParseCanonical(input, out var parsed));
        Assert.Equal(expected, parsed);
        Assert.Equal(input, parsed.ToCanonicalCode());
    }

    [Fact]
    public void VietnamTime_ConvertsBetweenUtcAndAsiaHoChiMinhAccurately()
    {
        var morningStartUtc = VietnamTime.FromVietnamLocal(new DateOnly(2027, 1, 10), new TimeOnly(7, 0));
        var morningEndUtc = VietnamTime.FromVietnamLocal(new DateOnly(2027, 1, 10), new TimeOnly(15, 0));
        var nightStartUtc = VietnamTime.FromVietnamLocal(new DateOnly(2027, 1, 10), new TimeOnly(22, 0));
        var nightEndUtc = VietnamTime.FromVietnamLocal(new DateOnly(2027, 1, 11), new TimeOnly(7, 0));

        Assert.Equal(new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Utc), morningStartUtc);
        Assert.Equal(new DateTime(2027, 1, 10, 8, 0, 0, DateTimeKind.Utc), morningEndUtc);
        Assert.Equal(new DateTime(2027, 1, 10, 15, 0, 0, DateTimeKind.Utc), nightStartUtc);
        Assert.Equal(new DateTime(2027, 1, 11, 0, 0, 0, DateTimeKind.Utc), nightEndUtc);

        var localStart = VietnamTime.ToVietnamTime(nightStartUtc);
        Assert.Equal(TimeSpan.FromHours(7), localStart.Offset);
        Assert.Equal(new DateTime(2027, 1, 10, 22, 0, 0), localStart.DateTime);
        Assert.Equal(new DateOnly(2027, 1, 10), VietnamTime.ToVietnamDate(nightStartUtc));

        Assert.False(VietnamTime.IsOvernightShift(morningStartUtc, morningEndUtc));
        Assert.True(VietnamTime.IsOvernightShift(nightStartUtc, nightEndUtc));

        var (dayStart, dayEnd) = VietnamTime.GetVietnamDayRangeUtc(new DateOnly(2027, 1, 10));
        Assert.Equal(new DateTime(2027, 1, 9, 17, 0, 0, DateTimeKind.Utc), dayStart);
        Assert.Equal(new DateTime(2027, 1, 10, 17, 0, 0, DateTimeKind.Utc), dayEnd);
        Assert.False(VietnamTime.IsOvernightShift(dayStart, dayEnd));
    }

    [Fact]
    public void VietnamTime_RejectsNonUtcDateTime()
    {
        var unspecified = new DateTime(2027, 1, 10, 7, 0, 0, DateTimeKind.Unspecified);
        var local = new DateTime(2027, 1, 10, 7, 0, 0, DateTimeKind.Local);

        Assert.Throws<ArgumentException>(() => VietnamTime.ToVietnamTime(unspecified));
        Assert.Throws<ArgumentException>(() => VietnamTime.ToVietnamTime(local));
    }

    [Fact]
    public void NewStaffEntities_UseSafeDefaultsAndUtcTimestamps()
    {
        var before = DateTime.UtcNow;
        var skill = new StaffSkill();
        var schedule = new StaffSchedule();
        var after = DateTime.UtcNow;

        Assert.True(skill.IsActive);
        Assert.Null(skill.DeactivatedAt);
        Assert.Null(skill.DeactivatedByUserId);
        Assert.Equal(DateTimeKind.Utc, skill.AssignedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, skill.CreatedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, skill.UpdatedAt.Kind);
        Assert.InRange(skill.CreatedAt, before, after);

        Assert.Equal(StaffScheduleStatus.Scheduled, schedule.Status);
        Assert.Null(schedule.CancelledAt);
        Assert.Null(schedule.CancelledByUserId);
        Assert.Equal(DateTimeKind.Utc, schedule.CreatedAt.Kind);
        Assert.Equal(DateTimeKind.Utc, schedule.UpdatedAt.Kind);
        Assert.InRange(schedule.CreatedAt, before, after);
    }
}
