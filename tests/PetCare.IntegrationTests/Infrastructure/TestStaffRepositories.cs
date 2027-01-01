using System.Collections.Concurrent;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Repositories.Interfaces;

namespace PetCare.IntegrationTests.Infrastructure;

internal sealed class TestStaffSkillRepository(TestUserRepository users) : IStaffSkillRepository
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();

    public List<StaffSkill> Skills { get; } = [];

    public TimeSpan DelayInsideLock { get; set; } = TimeSpan.Zero;

    public Task<IReadOnlyList<StaffSkill>> ListByStaffAsync(
        Guid staffUserId,
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<StaffSkill> result = Skills
            .Where(skill => skill.StaffUserId == staffUserId && (includeInactive || skill.IsActive))
            .OrderByDescending(skill => skill.IsActive)
            .ThenBy(skill => skill.SkillCode)
            .ThenByDescending(skill => skill.AssignedAt)
            .ThenBy(skill => skill.Id)
            .ToArray();

        return Task.FromResult(result);
    }

    public Task<StaffSkill?> GetByIdAsync(
        Guid staffUserId,
        Guid skillId,
        bool trackChanges,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Skills.SingleOrDefault(skill =>
            skill.Id == skillId && skill.StaffUserId == staffUserId));
    }

    public Task<bool> ExistsActiveSkillAsync(
        Guid staffUserId,
        StaffSkillCode skillCode,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Skills.Any(skill =>
            skill.StaffUserId == staffUserId &&
            skill.SkillCode == skillCode &&
            skill.IsActive));
    }

    public async Task<T> WithStaffLockAsync<T>(
        Guid staffUserId,
        Func<User?, Task<T>> work,
        CancellationToken cancellationToken)
    {
        var semaphore = _locks.GetOrAdd(staffUserId, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(cancellationToken);
        try
        {
            if (DelayInsideLock > TimeSpan.Zero)
            {
                await Task.Delay(DelayInsideLock, cancellationToken);
            }

            var staff = await users.GetByIdAsync(staffUserId, cancellationToken);
            return await work(staff);
        }
        finally
        {
            semaphore.Release();
        }
    }

    public Task AddAsync(StaffSkill skill, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (skill.Id == Guid.Empty)
        {
            skill.Id = Guid.NewGuid();
        }

        skill.StaffUser = users.Users.Single(u => u.Id == skill.StaffUserId);
        Skills.Add(skill);
        return Task.CompletedTask;
    }

    public Task SaveAsync(AuditLog? auditLog, CancellationToken cancellationToken) =>
        auditLog is null
            ? users.SaveChangesAsync(cancellationToken)
            : users.SavePasswordChangeAsync(auditLog, cancellationToken);
}

internal sealed class TestStaffScheduleRepository(TestUserRepository users) : IStaffScheduleRepository
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();

    public List<StaffSchedule> Schedules { get; } = [];

    public TimeSpan DelayInsideLock { get; set; } = TimeSpan.Zero;

    public Task<(IReadOnlyList<StaffSchedule> Items, int Total)> ListAsync(
        Guid? staffUserId,
        DateTime? fromUtc,
        DateTime? toUtc,
        StaffScheduleStatus? status,
        StaffShiftType? shiftType,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var query = Schedules.AsEnumerable();
        if (staffUserId.HasValue)
        {
            query = query.Where(schedule => schedule.StaffUserId == staffUserId.Value);
        }

        if (fromUtc.HasValue && toUtc.HasValue)
        {
            query = query.Where(schedule =>
                schedule.StartTimeUtc < toUtc.Value &&
                fromUtc.Value < schedule.EndTimeUtc);
        }
        else if (fromUtc.HasValue)
        {
            query = query.Where(schedule => schedule.EndTimeUtc > fromUtc.Value);
        }
        else if (toUtc.HasValue)
        {
            query = query.Where(schedule => schedule.StartTimeUtc < toUtc.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(schedule => schedule.Status == status.Value);
        }

        if (shiftType.HasValue)
        {
            query = query.Where(schedule => schedule.ShiftType == shiftType.Value);
        }

        var ordered = query
            .OrderBy(schedule => schedule.StartTimeUtc)
            .ThenBy(schedule => schedule.EndTimeUtc)
            .ThenBy(schedule => schedule.Id)
            .ToArray();

        IReadOnlyList<StaffSchedule> items = ordered
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToArray();

        return Task.FromResult((items, ordered.Length));
    }

    public Task<StaffSchedule?> GetByIdAsync(
        Guid scheduleId,
        bool trackChanges,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Schedules.SingleOrDefault(schedule => schedule.Id == scheduleId));
    }

    public Task<Guid?> GetStaffUserIdByScheduleIdAsync(
        Guid scheduleId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Schedules.SingleOrDefault(schedule => schedule.Id == scheduleId)?.StaffUserId);
    }

    public Task<bool> HasOverlapAsync(
        Guid staffUserId,
        DateTime startTimeUtc,
        DateTime endTimeUtc,
        Guid? excludeScheduleId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var overlap = Schedules.Any(schedule =>
            schedule.StaffUserId == staffUserId &&
            schedule.Status == StaffScheduleStatus.Scheduled &&
            schedule.StartTimeUtc < endTimeUtc &&
            startTimeUtc < schedule.EndTimeUtc &&
            (!excludeScheduleId.HasValue || schedule.Id != excludeScheduleId.Value));

        return Task.FromResult(overlap);
    }

    public async Task<T> WithStaffLockAsync<T>(
        Guid staffUserId,
        Func<User?, Task<T>> work,
        CancellationToken cancellationToken)
    {
        var semaphore = _locks.GetOrAdd(staffUserId, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(cancellationToken);
        try
        {
            if (DelayInsideLock > TimeSpan.Zero)
            {
                await Task.Delay(DelayInsideLock, cancellationToken);
            }

            var staff = await users.GetByIdAsync(staffUserId, cancellationToken);
            return await work(staff);
        }
        finally
        {
            semaphore.Release();
        }
    }

    public Task AddAsync(StaffSchedule schedule, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (schedule.Id == Guid.Empty)
        {
            schedule.Id = Guid.NewGuid();
        }

        schedule.StaffUser = users.Users.Single(u => u.Id == schedule.StaffUserId);
        Schedules.Add(schedule);
        return Task.CompletedTask;
    }

    public Task SaveAsync(AuditLog? auditLog, CancellationToken cancellationToken) =>
        auditLog is null
            ? users.SaveChangesAsync(cancellationToken)
            : users.SavePasswordChangeAsync(auditLog, cancellationToken);
}
