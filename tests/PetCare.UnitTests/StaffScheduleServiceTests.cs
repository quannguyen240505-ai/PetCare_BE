using Microsoft.AspNetCore.Http;
using PetCare.API.Common;
using PetCare.API.DTOs.Staff;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Interfaces;
using PetCare.API.Services.Implementations;
using Xunit;

namespace PetCare.UnitTests;

public sealed class StaffScheduleServiceTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CreateAsync_TemplateShifts_ResolveVietnamTimezoneAndOvernightFlag()
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var staff = CreateUser(UserRole.Staff, "staff1");
        var (service, repo) = CreateSut(manager, staff);

        var morning = await service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
        {
            StaffId = staff.Id,
            ShiftType = "MORNING",
            WorkDate = new DateOnly(2027, 1, 10)
        }, Ct);

        var night = await service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
        {
            StaffId = staff.Id,
            ShiftType = "NIGHT",
            WorkDate = new DateOnly(2027, 1, 10)
        }, Ct);

        Assert.Equal(new DateTime(2027, 1, 10, 0, 0, 0, DateTimeKind.Utc), morning.StartTimeUtc);
        Assert.Equal(new DateTime(2027, 1, 10, 8, 0, 0, DateTimeKind.Utc), morning.EndTimeUtc);
        Assert.Equal(new DateTimeOffset(2027, 1, 10, 7, 0, 0, TimeSpan.FromHours(7)), morning.StartTimeLocal);
        Assert.Equal(new DateTimeOffset(2027, 1, 10, 15, 0, 0, TimeSpan.FromHours(7)), morning.EndTimeLocal);
        Assert.False(morning.IsOvernight);

        Assert.Equal(new DateTime(2027, 1, 10, 15, 0, 0, DateTimeKind.Utc), night.StartTimeUtc);
        Assert.Equal(new DateTime(2027, 1, 11, 0, 0, 0, DateTimeKind.Utc), night.EndTimeUtc);
        Assert.Equal(new DateTimeOffset(2027, 1, 10, 22, 0, 0, TimeSpan.FromHours(7)), night.StartTimeLocal);
        Assert.Equal(new DateTimeOffset(2027, 1, 11, 7, 0, 0, TimeSpan.FromHours(7)), night.EndTimeLocal);
        Assert.True(night.IsOvernight);
        Assert.Equal(2, repo.AuditLogs.Count);
    }

    [Fact]
    public async Task CreateAsync_AdjacentHalfOpenShifts_AreAllowedIncludingAcrossMidnight()
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var staff = CreateUser(UserRole.Staff, "staff1");
        var (service, _) = CreateSut(manager, staff);

        // Ca sáng 07:00-15:00, ca tùy chỉnh 15:00-22:00, ca đêm 22:00-07:00 hôm sau, ca sáng hôm sau 07:00-15:00.
        await service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
        {
            StaffId = staff.Id,
            ShiftType = "MORNING",
            WorkDate = new DateOnly(2027, 1, 10)
        }, Ct);

        await service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
        {
            StaffId = staff.Id,
            ShiftType = "CUSTOM",
            StartTime = new DateTimeOffset(2027, 1, 10, 15, 0, 0, TimeSpan.FromHours(7)),
            EndTime = new DateTimeOffset(2027, 1, 10, 22, 0, 0, TimeSpan.FromHours(7)),
            BreakStart = new DateTimeOffset(2027, 1, 10, 18, 0, 0, TimeSpan.FromHours(7)),
            BreakEnd = new DateTimeOffset(2027, 1, 10, 18, 30, 0, TimeSpan.FromHours(7))
        }, Ct);

        await service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
        {
            StaffId = staff.Id,
            ShiftType = "NIGHT",
            WorkDate = new DateOnly(2027, 1, 10)
        }, Ct);

        var nextMorning = await service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
        {
            StaffId = staff.Id,
            ShiftType = "MORNING",
            WorkDate = new DateOnly(2027, 1, 11)
        }, Ct);

        Assert.Equal("SCHEDULED", nextMorning.Status);
    }

    [Theory]
    [InlineData(14, 0, 22, 0)] // Partial overlap with 07:00-15:00 (Morning + Afternoon)
    [InlineData(9, 0, 12, 0)]  // Contained inside 07:00-15:00
    [InlineData(6, 0, 16, 0)]  // Encloses 07:00-15:00
    [InlineData(7, 0, 15, 0)]  // Exact duplicate
    public async Task CreateAsync_OverlappingRanges_ThrowConflict(int startHour, int startMin, int endHour, int endMin)
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var staff = CreateUser(UserRole.Staff, "staff1");
        var (service, _) = CreateSut(manager, staff);

        await service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
        {
            StaffId = staff.Id,
            ShiftType = "MORNING",
            WorkDate = new DateOnly(2027, 1, 10)
        }, Ct);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
            {
                StaffId = staff.Id,
                ShiftType = "CUSTOM",
                StartTime = new DateTimeOffset(2027, 1, 10, startHour, startMin, 0, TimeSpan.FromHours(7)),
                EndTime = new DateTimeOffset(2027, 1, 10, endHour, endMin, 0, TimeSpan.FromHours(7))
            }, Ct));

        Assert.Equal(StatusCodes.Status409Conflict, error.StatusCode);
        Assert.Equal("STAFF_SCHEDULE_OVERLAP", error.ErrorCode);
    }

    [Fact]
    public async Task CreateAsync_CrossDayOverlapWithNightShift_ThrowsConflict()
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var staff = CreateUser(UserRole.Staff, "staff1");
        var (service, _) = CreateSut(manager, staff);

        await service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
        {
            StaffId = staff.Id,
            ShiftType = "NIGHT",
            WorkDate = new DateOnly(2027, 1, 10)
        }, Ct);

        var error = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
            {
                StaffId = staff.Id,
                ShiftType = "CUSTOM",
                StartTime = new DateTimeOffset(2027, 1, 11, 6, 30, 0, TimeSpan.FromHours(7)),
                EndTime = new DateTimeOffset(2027, 1, 11, 14, 0, 0, TimeSpan.FromHours(7))
            }, Ct));

        Assert.Equal(StatusCodes.Status409Conflict, error.StatusCode);
        Assert.Equal("STAFF_SCHEDULE_OVERLAP", error.ErrorCode);
    }

    [Fact]
    public async Task CreateAsync_InvalidTimeRangesAndBreaks_ThrowBadRequest()
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var staff = CreateUser(UserRole.Staff, "staff1");
        var (service, _) = CreateSut(manager, staff);

        // Start == End
        var equal = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
            {
                StaffId = staff.Id,
                ShiftType = "CUSTOM",
                StartTime = new DateTimeOffset(2027, 1, 10, 8, 0, 0, TimeSpan.FromHours(7)),
                EndTime = new DateTimeOffset(2027, 1, 10, 8, 0, 0, TimeSpan.FromHours(7))
            }, Ct));
        Assert.Equal("INVALID_SCHEDULE_TIME_RANGE", equal.ErrorCode);

        // End < Start
        var reversed = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
            {
                StaffId = staff.Id,
                ShiftType = "CUSTOM",
                StartTime = new DateTimeOffset(2027, 1, 10, 15, 0, 0, TimeSpan.FromHours(7)),
                EndTime = new DateTimeOffset(2027, 1, 10, 7, 0, 0, TimeSpan.FromHours(7))
            }, Ct));
        Assert.Equal("INVALID_SCHEDULE_TIME_RANGE", reversed.ErrorCode);

        // > 24h
        var tooLong = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
            {
                StaffId = staff.Id,
                ShiftType = "CUSTOM",
                StartTime = new DateTimeOffset(2027, 1, 10, 7, 0, 0, TimeSpan.FromHours(7)),
                EndTime = new DateTimeOffset(2027, 1, 11, 7, 1, 0, TimeSpan.FromHours(7))
            }, Ct));
        Assert.Equal("INVALID_SCHEDULE_TIME_RANGE", tooLong.ErrorCode);

        // Break on DAY_OFF
        var breakOnDayOff = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
            {
                StaffId = staff.Id,
                ShiftType = "DAY_OFF",
                WorkDate = new DateOnly(2027, 1, 10),
                BreakStart = new DateTimeOffset(2027, 1, 10, 12, 0, 0, TimeSpan.FromHours(7)),
                BreakEnd = new DateTimeOffset(2027, 1, 10, 13, 0, 0, TimeSpan.FromHours(7))
            }, Ct));
        Assert.Equal("INVALID_SCHEDULE_BREAK", breakOnDayOff.ErrorCode);

        // Break outside shift
        var breakOutside = await Assert.ThrowsAsync<AppException>(() =>
            service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
            {
                StaffId = staff.Id,
                ShiftType = "MORNING",
                WorkDate = new DateOnly(2027, 1, 10),
                BreakStart = new DateTimeOffset(2027, 1, 10, 14, 30, 0, TimeSpan.FromHours(7)),
                BreakEnd = new DateTimeOffset(2027, 1, 10, 15, 0, 0, TimeSpan.FromHours(7))
            }, Ct));
        Assert.Equal("INVALID_SCHEDULE_BREAK", breakOutside.ErrorCode);
    }

    [Fact]
    public async Task UpdateAndCancel_EnforceOverlapAndHistoryPreservation()
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var staff = CreateUser(UserRole.Staff, "staff1");
        var (service, repo) = CreateSut(manager, staff);

        var first = await service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
        {
            StaffId = staff.Id,
            ShiftType = "MORNING",
            WorkDate = new DateOnly(2027, 1, 10)
        }, Ct);

        var second = await service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
        {
            StaffId = staff.Id,
            ShiftType = "NIGHT",
            WorkDate = new DateOnly(2027, 1, 10)
        }, Ct);

        // Update causing overlap with second shift -> 409
        var overlap = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(manager.Id, first.Id, new UpdateStaffScheduleRequest
            {
                ShiftType = "CUSTOM",
                StartTime = new DateTimeOffset(2027, 1, 10, 15, 0, 0, TimeSpan.FromHours(7)),
                EndTime = new DateTimeOffset(2027, 1, 10, 23, 0, 0, TimeSpan.FromHours(7))
            }, Ct));
        Assert.Equal("STAFF_SCHEDULE_OVERLAP", overlap.ErrorCode);

        // Valid non-overlapping update -> 200
        var updated = await service.UpdateAsync(manager.Id, first.Id, new UpdateStaffScheduleRequest
        {
            ShiftType = "CUSTOM",
            StartTime = new DateTimeOffset(2027, 1, 10, 8, 0, 0, TimeSpan.FromHours(7)),
            EndTime = new DateTimeOffset(2027, 1, 10, 16, 0, 0, TimeSpan.FromHours(7)),
            Notes = "Adjusted shift"
        }, Ct);
        Assert.Equal("CUSTOM", updated.ShiftType);
        Assert.Equal("Adjusted shift", updated.Notes);

        // Cancel preserves record and allows re-creating in the same slot
        var cancelled = await service.CancelAsync(manager.Id, first.Id, new CancelStaffScheduleRequest
        {
            Reason = "Staff requested leave"
        }, Ct);
        Assert.Equal("CANCELLED", cancelled.Status);
        Assert.Equal(manager.Id, cancelled.CancelledByUserId);
        Assert.Equal("Staff requested leave", cancelled.CancellationReason);
        Assert.NotNull(cancelled.CancelledAtUtc);

        // Update cancelled shift fails
        var updateCancelled = await Assert.ThrowsAsync<AppException>(() =>
            service.UpdateAsync(manager.Id, first.Id, new UpdateStaffScheduleRequest
            {
                ShiftType = "MORNING",
                WorkDate = new DateOnly(2027, 1, 10)
            }, Ct));
        Assert.Equal("SCHEDULE_ALREADY_CANCELLED", updateCancelled.ErrorCode);

        // Re-creating in freed slot succeeds
        var replacement = await service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
        {
            StaffId = staff.Id,
            ShiftType = "MORNING",
            WorkDate = new DateOnly(2027, 1, 10)
        }, Ct);
        Assert.NotEqual(first.Id, replacement.Id);
        Assert.Equal(3, repo.Schedules.Count);
        Assert.Contains(repo.Schedules, s => s.Id == first.Id && s.Status == StaffScheduleStatus.Cancelled);
    }

    [Fact]
    public async Task CreateAsync_ConcurrentOverlappingRequests_OnlyOneSucceeds()
    {
        var manager = CreateUser(UserRole.Manager, "manager");
        var staff = CreateUser(UserRole.Staff, "staff1");
        var (service, repo) = CreateSut(manager, staff);
        repo.DelayInsideLock = TimeSpan.FromMilliseconds(40);

        var tasks = Enumerable.Range(0, 2)
            .Select(_ => Task.Run(async () =>
            {
                try
                {
                    await service.CreateAsync(manager.Id, new CreateStaffScheduleRequest
                    {
                        StaffId = staff.Id,
                        ShiftType = "MORNING",
                        WorkDate = new DateOnly(2027, 1, 10)
                    }, Ct);
                    return (Success: true, ErrorCode: (string?)null);
                }
                catch (AppException ex)
                {
                    return (Success: false, ErrorCode: ex.ErrorCode);
                }
            }, Ct))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        Assert.Single(results, r => r.Success);
        var failed = Assert.Single(results, r => !r.Success);
        Assert.Equal("STAFF_SCHEDULE_OVERLAP", failed.ErrorCode);
        Assert.Single(repo.Schedules, s => s.Status == StaffScheduleStatus.Scheduled);
    }

    private static (StaffScheduleService Service, FakeStaffScheduleRepo Repo) CreateSut(params User[] users)
    {
        var repo = new FakeStaffScheduleRepo(users);
        return (new StaffScheduleService(repo), repo);
    }

    private static User CreateUser(UserRole role, string username, UserStatus status = UserStatus.Active) => new()
    {
        Id = Guid.NewGuid(),
        Username = username,
        FullName = $"Test {username}",
        Email = $"{username}@example.test",
        PhoneNumber = "0900000000",
        Role = role,
        Status = status,
        EmailVerifiedAt = DateTime.UtcNow
    };

    private sealed class FakeStaffScheduleRepo(params User[] users) : IStaffScheduleRepository
    {
        private readonly SemaphoreSlim _lock = new(1, 1);
        public List<User> Users { get; } = [.. users];
        public List<StaffSchedule> Schedules { get; } = [];
        public List<AuditLog> AuditLogs { get; } = [];
        public TimeSpan DelayInsideLock { get; set; } = TimeSpan.Zero;

        public Task<(IReadOnlyList<StaffSchedule> Items, int Total)> ListAsync(
            Guid? staffUserId, DateTime? fromUtc, DateTime? toUtc,
            StaffScheduleStatus? status, StaffShiftType? shiftType,
            int page, int pageSize, CancellationToken ct)
        {
            var query = Schedules.AsEnumerable();
            if (staffUserId.HasValue) query = query.Where(s => s.StaffUserId == staffUserId.Value);
            if (fromUtc.HasValue && toUtc.HasValue) query = query.Where(s => s.StartTimeUtc < toUtc.Value && fromUtc.Value < s.EndTimeUtc);
            else if (fromUtc.HasValue) query = query.Where(s => s.EndTimeUtc > fromUtc.Value);
            else if (toUtc.HasValue) query = query.Where(s => s.StartTimeUtc < toUtc.Value);
            if (status.HasValue) query = query.Where(s => s.Status == status.Value);
            if (shiftType.HasValue) query = query.Where(s => s.ShiftType == shiftType.Value);

            var ordered = query.OrderBy(s => s.StartTimeUtc).ThenBy(s => s.EndTimeUtc).ThenBy(s => s.Id).ToArray();
            IReadOnlyList<StaffSchedule> pageItems = ordered.Skip((page - 1) * pageSize).Take(pageSize).ToArray();
            return Task.FromResult((pageItems, ordered.Length));
        }

        public Task<StaffSchedule?> GetByIdAsync(Guid scheduleId, bool trackChanges, CancellationToken ct) =>
            Task.FromResult(Schedules.SingleOrDefault(s => s.Id == scheduleId));

        public Task<Guid?> GetStaffUserIdByScheduleIdAsync(Guid scheduleId, CancellationToken ct) =>
            Task.FromResult(Schedules.SingleOrDefault(s => s.Id == scheduleId)?.StaffUserId);

        public Task<bool> HasOverlapAsync(Guid staffUserId, DateTime startTimeUtc, DateTime endTimeUtc, Guid? excludeScheduleId, CancellationToken ct) =>
            Task.FromResult(Schedules.Any(s =>
                s.StaffUserId == staffUserId &&
                s.Status == StaffScheduleStatus.Scheduled &&
                s.StartTimeUtc < endTimeUtc &&
                startTimeUtc < s.EndTimeUtc &&
                (!excludeScheduleId.HasValue || s.Id != excludeScheduleId.Value)));

        public async Task<T> WithStaffLockAsync<T>(Guid staffUserId, Func<User?, Task<T>> work, CancellationToken ct)
        {
            await _lock.WaitAsync(ct);
            try
            {
                if (DelayInsideLock > TimeSpan.Zero)
                {
                    await Task.Delay(DelayInsideLock, ct);
                }

                var user = Users.SingleOrDefault(u => u.Id == staffUserId);
                return await work(user);
            }
            finally
            {
                _lock.Release();
            }
        }

        public Task AddAsync(StaffSchedule schedule, CancellationToken ct)
        {
            schedule.StaffUser = Users.Single(u => u.Id == schedule.StaffUserId);
            Schedules.Add(schedule);
            return Task.CompletedTask;
        }

        public Task SaveAsync(AuditLog? auditLog, CancellationToken ct)
        {
            if (auditLog is not null)
            {
                AuditLogs.Add(auditLog);
            }

            return Task.CompletedTask;
        }
    }
}
