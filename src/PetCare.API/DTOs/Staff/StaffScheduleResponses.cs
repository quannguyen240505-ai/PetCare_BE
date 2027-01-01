using PetCare.API.Common;
using PetCare.API.Entities;
using PetCare.API.Enums;

namespace PetCare.API.DTOs.Staff;

public sealed record StaffScheduleResponse(
    Guid Id,
    Guid StaffId,
    string StaffFullName,
    string ShiftType,
    string Status,
    DateOnly WorkDateLocal,
    DateTime StartTimeUtc,
    DateTime EndTimeUtc,
    DateTimeOffset StartTimeLocal,
    DateTimeOffset EndTimeLocal,
    DateTime? BreakStartUtc,
    DateTime? BreakEndUtc,
    DateTimeOffset? BreakStartLocal,
    DateTimeOffset? BreakEndLocal,
    bool IsOvernight,
    string TimeZone,
    string? Notes,
    Guid CreatedByUserId,
    Guid? UpdatedByUserId,
    Guid? CancelledByUserId,
    DateTime? CancelledAtUtc,
    DateTimeOffset? CancelledAtLocal,
    string? CancellationReason,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static StaffScheduleResponse FromEntity(StaffSchedule schedule, string staffFullName) => new(
        schedule.Id,
        schedule.StaffUserId,
        staffFullName,
        schedule.ShiftType.ToCanonicalCode(),
        schedule.Status.ToCanonicalCode(),
        VietnamTime.ToVietnamDate(schedule.StartTimeUtc),
        schedule.StartTimeUtc,
        schedule.EndTimeUtc,
        VietnamTime.ToVietnamTime(schedule.StartTimeUtc),
        VietnamTime.ToVietnamTime(schedule.EndTimeUtc),
        schedule.BreakStartUtc,
        schedule.BreakEndUtc,
        VietnamTime.ToVietnamTime(schedule.BreakStartUtc),
        VietnamTime.ToVietnamTime(schedule.BreakEndUtc),
        VietnamTime.IsOvernightShift(schedule.StartTimeUtc, schedule.EndTimeUtc),
        VietnamTime.IanaTimeZoneId,
        schedule.Notes,
        schedule.CreatedByUserId,
        schedule.UpdatedByUserId,
        schedule.CancelledByUserId,
        schedule.CancelledAt,
        VietnamTime.ToVietnamTime(schedule.CancelledAt),
        schedule.CancellationReason,
        schedule.CreatedAt,
        schedule.UpdatedAt);
}

public sealed record StaffSchedulePage(
    IReadOnlyList<StaffScheduleResponse> Items,
    int Page,
    int PageSize,
    int Total);
