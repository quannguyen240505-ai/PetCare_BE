using System.Text.Json;
using PetCare.API.Common;
using PetCare.API.DTOs.Staff;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Interfaces;
using PetCare.API.Services.Interfaces;

namespace PetCare.API.Services.Implementations;

public sealed class StaffScheduleService(IStaffScheduleRepository schedules) : IStaffScheduleService
{
    private static readonly TimeSpan MaxShiftDuration = TimeSpan.FromHours(24);
    private static readonly TimeOnly MorningStart = new(7, 0);
    private static readonly TimeOnly MorningEnd = new(15, 0);
    private static readonly TimeOnly AfternoonStart = new(14, 0);
    private static readonly TimeOnly AfternoonEnd = new(22, 0);
    private static readonly TimeOnly NightStart = new(22, 0);
    private static readonly TimeOnly NightEnd = new(7, 0);

    public async Task<StaffSchedulePage> ListAsync(
        StaffScheduleListRequest request,
        CancellationToken cancellationToken)
    {
        if (request.StaffId.HasValue && request.StaffId.Value == Guid.Empty)
        {
            throw new AppException(
                "Invalid staffId filter.",
                "INVALID_SCHEDULE_FILTER",
                StatusCodes.Status400BadRequest);
        }

        return await ListCoreAsync(request.StaffId, request, cancellationToken);
    }

    public Task<StaffSchedulePage> ListMineAsync(
        Guid staffUserId,
        MyStaffScheduleListRequest request,
        CancellationToken cancellationToken) =>
        ListCoreAsync(staffUserId, request, cancellationToken);

    public async Task<StaffScheduleResponse> GetByIdAsync(
        Guid callerUserId,
        UserRole callerRole,
        Guid scheduleId,
        CancellationToken cancellationToken)
    {
        if (callerRole is not (UserRole.Staff or UserRole.Manager))
        {
            throw Forbidden();
        }

        var schedule = await schedules.GetByIdAsync(scheduleId, trackChanges: false, cancellationToken);
        if (schedule is null)
        {
            throw ScheduleNotFound();
        }

        if (callerRole == UserRole.Staff && schedule.StaffUserId != callerUserId)
        {
            throw Forbidden();
        }

        return StaffScheduleResponse.FromEntity(schedule, schedule.StaffUser?.FullName ?? string.Empty);
    }

    public async Task<StaffScheduleResponse> CreateAsync(
        Guid actorUserId,
        CreateStaffScheduleRequest request,
        CancellationToken cancellationToken)
    {
        if (!request.StaffId.HasValue || request.StaffId.Value == Guid.Empty)
        {
            throw new AppException(
                "A valid staffId is required.",
                "INVALID_STAFF_ID",
                StatusCodes.Status400BadRequest);
        }

        var staffId = request.StaffId.Value;
        var shiftType = ParseShiftType(request.ShiftType);
        var (startUtc, endUtc, breakStartUtc, breakEndUtc) = ResolveAndValidateTimeWindow(shiftType, request);
        var notes = CleanOptionalText(request.Notes);

        return await schedules.WithStaffLockAsync(staffId, async staffUser =>
        {
            ValidateStaffAccount(staffUser, requireActive: true);

            if (await schedules.HasOverlapAsync(staffId, startUtc, endUtc, excludeScheduleId: null, cancellationToken))
            {
                throw OverlapConflict();
            }

            var now = DateTime.UtcNow;
            var schedule = new StaffSchedule
            {
                Id = Guid.NewGuid(),
                StaffUserId = staffId,
                ShiftType = shiftType,
                Status = StaffScheduleStatus.Scheduled,
                StartTimeUtc = startUtc,
                EndTimeUtc = endUtc,
                BreakStartUtc = breakStartUtc,
                BreakEndUtc = breakEndUtc,
                Notes = notes,
                CreatedByUserId = actorUserId,
                CreatedAt = now,
                UpdatedAt = now
            };

            await schedules.AddAsync(schedule, cancellationToken);

            var audit = new AuditLog
            {
                Id = Guid.NewGuid(),
                ActorUserId = actorUserId,
                Action = "STAFF_SCHEDULE_CREATED",
                EntityType = nameof(StaffSchedule),
                EntityId = schedule.Id,
                NewValues = SerializeScheduleSnapshot(schedule),
                CreatedAt = now
            };

            await schedules.SaveAsync(audit, cancellationToken);
            return StaffScheduleResponse.FromEntity(schedule, staffUser!.FullName);
        }, cancellationToken);
    }

    public async Task<StaffScheduleResponse> UpdateAsync(
        Guid actorUserId,
        Guid scheduleId,
        UpdateStaffScheduleRequest request,
        CancellationToken cancellationToken)
    {
        var shiftType = ParseShiftType(request.ShiftType);
        var (startUtc, endUtc, breakStartUtc, breakEndUtc) = ResolveAndValidateTimeWindow(shiftType, request);
        var notes = CleanOptionalText(request.Notes);

        var staffUserId = await schedules.GetStaffUserIdByScheduleIdAsync(scheduleId, cancellationToken);
        if (!staffUserId.HasValue)
        {
            throw ScheduleNotFound();
        }

        return await schedules.WithStaffLockAsync(staffUserId.Value, async staffUser =>
        {
            var schedule = await schedules.GetByIdAsync(scheduleId, trackChanges: true, cancellationToken);
            if (schedule is null)
            {
                throw ScheduleNotFound();
            }

            if (schedule.Status != StaffScheduleStatus.Scheduled)
            {
                throw AlreadyCancelled();
            }

            ValidateStaffAccount(staffUser, requireActive: true);

            if (await schedules.HasOverlapAsync(
                    staffUser!.Id,
                    startUtc,
                    endUtc,
                    excludeScheduleId: schedule.Id,
                    cancellationToken))
            {
                throw OverlapConflict();
            }

            var oldValues = SerializeScheduleSnapshot(schedule);
            var now = DateTime.UtcNow;

            schedule.ShiftType = shiftType;
            schedule.StartTimeUtc = startUtc;
            schedule.EndTimeUtc = endUtc;
            schedule.BreakStartUtc = breakStartUtc;
            schedule.BreakEndUtc = breakEndUtc;
            schedule.Notes = notes;
            schedule.UpdatedByUserId = actorUserId;
            schedule.UpdatedAt = now;

            var audit = new AuditLog
            {
                Id = Guid.NewGuid(),
                ActorUserId = actorUserId,
                Action = "STAFF_SCHEDULE_UPDATED",
                EntityType = nameof(StaffSchedule),
                EntityId = schedule.Id,
                OldValues = oldValues,
                NewValues = SerializeScheduleSnapshot(schedule),
                CreatedAt = now
            };

            await schedules.SaveAsync(audit, cancellationToken);
            return StaffScheduleResponse.FromEntity(schedule, staffUser.FullName);
        }, cancellationToken);
    }

    public async Task<StaffScheduleResponse> CancelAsync(
        Guid actorUserId,
        Guid scheduleId,
        CancelStaffScheduleRequest? request,
        CancellationToken cancellationToken)
    {
        var staffUserId = await schedules.GetStaffUserIdByScheduleIdAsync(scheduleId, cancellationToken);
        if (!staffUserId.HasValue)
        {
            throw ScheduleNotFound();
        }

        var reason = CleanOptionalText(request?.Reason);

        return await schedules.WithStaffLockAsync(staffUserId.Value, async staffUser =>
        {
            var schedule = await schedules.GetByIdAsync(scheduleId, trackChanges: true, cancellationToken);
            if (schedule is null)
            {
                throw ScheduleNotFound();
            }

            if (schedule.Status == StaffScheduleStatus.Cancelled)
            {
                throw AlreadyCancelled();
            }

            var oldValues = SerializeScheduleSnapshot(schedule);
            var now = DateTime.UtcNow;

            schedule.Status = StaffScheduleStatus.Cancelled;
            schedule.CancelledByUserId = actorUserId;
            schedule.CancelledAt = now;
            schedule.CancellationReason = reason;
            schedule.UpdatedByUserId = actorUserId;
            schedule.UpdatedAt = now;

            var audit = new AuditLog
            {
                Id = Guid.NewGuid(),
                ActorUserId = actorUserId,
                Action = "STAFF_SCHEDULE_CANCELLED",
                EntityType = nameof(StaffSchedule),
                EntityId = schedule.Id,
                OldValues = oldValues,
                NewValues = SerializeScheduleSnapshot(schedule),
                CreatedAt = now
            };

            await schedules.SaveAsync(audit, cancellationToken);
            var staffName = staffUser?.FullName ?? schedule.StaffUser?.FullName ?? string.Empty;
            return StaffScheduleResponse.FromEntity(schedule, staffName);
        }, cancellationToken);
    }

    private async Task<StaffSchedulePage> ListCoreAsync(
        Guid? staffUserId,
        MyStaffScheduleListRequest request,
        CancellationToken cancellationToken)
    {
        var status = ParseOptionalStatusFilter(request.Status);
        var shiftType = ParseOptionalShiftTypeFilter(request.ShiftType);
        var (fromUtc, toUtc) = ResolveFilterRange(request);

        var (items, total) = await schedules.ListAsync(
            staffUserId,
            fromUtc,
            toUtc,
            status,
            shiftType,
            request.Page,
            request.PageSize,
            cancellationToken);

        var responses = items
            .Select(schedule => StaffScheduleResponse.FromEntity(schedule, schedule.StaffUser?.FullName ?? string.Empty))
            .ToArray();

        return new StaffSchedulePage(responses, request.Page, request.PageSize, total);
    }

    private static (DateTime? FromUtc, DateTime? ToUtc) ResolveFilterRange(MyStaffScheduleListRequest request)
    {
        if (request.WorkDate.HasValue && (request.FromUtc.HasValue || request.ToUtc.HasValue))
        {
            throw new AppException(
                "Specify either workDate or fromUtc/toUtc filter, not both.",
                "INVALID_SCHEDULE_FILTER",
                StatusCodes.Status400BadRequest);
        }

        if (request.WorkDate.HasValue)
        {
            var (dayStart, dayEnd) = VietnamTime.GetVietnamDayRangeUtc(request.WorkDate.Value);
            return (dayStart, dayEnd);
        }

        var fromUtc = request.FromUtc?.UtcDateTime;
        var toUtc = request.ToUtc?.UtcDateTime;

        if (fromUtc.HasValue && toUtc.HasValue && toUtc.Value <= fromUtc.Value)
        {
            throw new AppException(
                "Filter toUtc must be after fromUtc.",
                "INVALID_SCHEDULE_FILTER",
                StatusCodes.Status400BadRequest);
        }

        return (fromUtc, toUtc);
    }

    private static (DateTime StartUtc, DateTime EndUtc, DateTime? BreakStartUtc, DateTime? BreakEndUtc)
        ResolveAndValidateTimeWindow(StaffShiftType shiftType, StaffScheduleMutationRequest request)
    {
        var hasWorkDate = request.WorkDate.HasValue;
        var hasStart = request.StartTime.HasValue;
        var hasEnd = request.EndTime.HasValue;

        if (hasStart != hasEnd)
        {
            throw InvalidTimeRange("Both startTime and endTime must be provided together.");
        }

        if (hasWorkDate && hasStart)
        {
            throw InvalidTimeRange("Specify either workDate for a template shift or explicit startTime and endTime, not both.");
        }

        if (!hasWorkDate && !hasStart)
        {
            throw InvalidTimeRange("Provide either workDate for a template shift or explicit startTime and endTime.");
        }

        DateTime startUtc;
        DateTime endUtc;

        if (hasWorkDate)
        {
            var date = request.WorkDate!.Value;
            (startUtc, endUtc) = shiftType switch
            {
                StaffShiftType.Morning => (
                    VietnamTime.FromVietnamLocal(date, MorningStart),
                    VietnamTime.FromVietnamLocal(date, MorningEnd)),
                StaffShiftType.Afternoon => (
                    VietnamTime.FromVietnamLocal(date, AfternoonStart),
                    VietnamTime.FromVietnamLocal(date, AfternoonEnd)),
                StaffShiftType.Night => (
                    VietnamTime.FromVietnamLocal(date, NightStart),
                    VietnamTime.FromVietnamLocal(date.AddDays(1), NightEnd)),
                StaffShiftType.DayOff => VietnamTime.GetVietnamDayRangeUtc(date),
                StaffShiftType.Custom => throw InvalidTimeRange("CUSTOM shifts require explicit startTime and endTime."),
                _ => throw InvalidTimeRange("Unsupported shift type.")
            };
        }
        else
        {
            startUtc = request.StartTime!.Value.UtcDateTime;
            endUtc = request.EndTime!.Value.UtcDateTime;
        }

        if (endUtc <= startUtc)
        {
            throw InvalidTimeRange("Schedule end time must be strictly after start time.");
        }

        if (endUtc - startUtc > MaxShiftDuration)
        {
            throw InvalidTimeRange("Schedule duration cannot exceed 24 hours.");
        }

        if (request.BreakStart.HasValue != request.BreakEnd.HasValue)
        {
            throw InvalidBreak("Both breakStart and breakEnd must be provided together.");
        }

        DateTime? breakStartUtc = null;
        DateTime? breakEndUtc = null;

        if (request.BreakStart.HasValue && request.BreakEnd.HasValue)
        {
            if (shiftType == StaffShiftType.DayOff)
            {
                throw InvalidBreak("Break times are not allowed for DAY_OFF schedules.");
            }

            breakStartUtc = request.BreakStart.Value.UtcDateTime;
            breakEndUtc = request.BreakEnd.Value.UtcDateTime;

            if (breakStartUtc <= startUtc || breakEndUtc <= breakStartUtc || breakEndUtc >= endUtc)
            {
                throw InvalidBreak("Break window must be strictly within the shift time range with breakEnd after breakStart.");
            }
        }

        return (startUtc, endUtc, breakStartUtc, breakEndUtc);
    }

    private static StaffShiftType ParseShiftType(string? value)
    {
        if (StaffShiftTypeExtensions.TryParseCanonical(value, out var shiftType))
        {
            return shiftType;
        }

        throw new AppException(
            "Invalid shift type.",
            "INVALID_SHIFT_TYPE",
            StatusCodes.Status400BadRequest);
    }

    private static StaffScheduleStatus? ParseOptionalStatusFilter(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (StaffScheduleStatusExtensions.TryParseCanonical(value, out var status))
        {
            return status;
        }

        throw new AppException(
            "Invalid schedule status filter.",
            "INVALID_SCHEDULE_FILTER",
            StatusCodes.Status400BadRequest);
    }

    private static StaffShiftType? ParseOptionalShiftTypeFilter(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (StaffShiftTypeExtensions.TryParseCanonical(value, out var shiftType))
        {
            return shiftType;
        }

        throw new AppException(
            "Invalid shiftType filter.",
            "INVALID_SCHEDULE_FILTER",
            StatusCodes.Status400BadRequest);
    }

    private static void ValidateStaffAccount(User? user, bool requireActive)
    {
        if (user is null)
        {
            throw new AppException(
                "Staff account not found.",
                "STAFF_NOT_FOUND",
                StatusCodes.Status404NotFound);
        }

        if (user.Role != UserRole.Staff)
        {
            throw new AppException(
                "Target account does not belong to the Staff role.",
                "USER_NOT_STAFF",
                StatusCodes.Status400BadRequest);
        }

        if (requireActive && user.Status != UserStatus.Active)
        {
            throw new AppException(
                "Target staff account is locked.",
                "STAFF_ACCOUNT_LOCKED",
                StatusCodes.Status409Conflict);
        }
    }

    private static string SerializeScheduleSnapshot(StaffSchedule schedule) =>
        JsonSerializer.Serialize(new
        {
            staffId = schedule.StaffUserId,
            shiftType = schedule.ShiftType.ToCanonicalCode(),
            status = schedule.Status.ToCanonicalCode(),
            startTimeUtc = schedule.StartTimeUtc,
            endTimeUtc = schedule.EndTimeUtc,
            breakStartUtc = schedule.BreakStartUtc,
            breakEndUtc = schedule.BreakEndUtc,
            cancellationReason = schedule.CancellationReason
        });

    private static string? CleanOptionalText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static AppException InvalidTimeRange(string message) =>
        new(message, "INVALID_SCHEDULE_TIME_RANGE", StatusCodes.Status400BadRequest);

    private static AppException InvalidBreak(string message) =>
        new(message, "INVALID_SCHEDULE_BREAK", StatusCodes.Status400BadRequest);

    private static AppException ScheduleNotFound() =>
        new("Staff schedule not found.", "STAFF_SCHEDULE_NOT_FOUND", StatusCodes.Status404NotFound);

    private static AppException OverlapConflict() =>
        new("The staff member already has an overlapping active schedule.", "STAFF_SCHEDULE_OVERLAP", StatusCodes.Status409Conflict);

    private static AppException AlreadyCancelled() =>
        new("The staff schedule has already been cancelled.", "SCHEDULE_ALREADY_CANCELLED", StatusCodes.Status409Conflict);

    private static AppException Forbidden() =>
        new("Access is forbidden.", "FORBIDDEN", StatusCodes.Status403Forbidden);
}
