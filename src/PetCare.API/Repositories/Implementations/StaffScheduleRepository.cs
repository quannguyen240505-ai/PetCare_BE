using Microsoft.EntityFrameworkCore;
using PetCare.API.Data;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Interfaces;

namespace PetCare.API.Repositories.Implementations;

public sealed class StaffScheduleRepository(PetCareDbContext db) : IStaffScheduleRepository
{
    public async Task<(IReadOnlyList<StaffSchedule> Items, int Total)> ListAsync(
        Guid? staffUserId,
        DateTime? fromUtc,
        DateTime? toUtc,
        StaffScheduleStatus? status,
        StaffShiftType? shiftType,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var query = db.StaffSchedules
            .AsNoTracking()
            .Include(schedule => schedule.StaffUser)
            .AsQueryable();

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

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(schedule => schedule.StartTimeUtc)
            .ThenBy(schedule => schedule.EndTimeUtc)
            .ThenBy(schedule => schedule.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return (items, total);
    }

    public Task<StaffSchedule?> GetByIdAsync(
        Guid scheduleId,
        bool trackChanges,
        CancellationToken cancellationToken)
    {
        var query = trackChanges ? db.StaffSchedules : db.StaffSchedules.AsNoTracking();
        return query
            .Include(schedule => schedule.StaffUser)
            .SingleOrDefaultAsync(schedule => schedule.Id == scheduleId, cancellationToken);
    }

    public Task<Guid?> GetStaffUserIdByScheduleIdAsync(
        Guid scheduleId,
        CancellationToken cancellationToken) =>
        db.StaffSchedules
            .AsNoTracking()
            .Where(schedule => schedule.Id == scheduleId)
            .Select(schedule => (Guid?)schedule.StaffUserId)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<bool> HasOverlapAsync(
        Guid staffUserId,
        DateTime startTimeUtc,
        DateTime endTimeUtc,
        Guid? excludeScheduleId,
        CancellationToken cancellationToken)
    {
        var query = db.StaffSchedules
            .AsNoTracking()
            .Where(schedule =>
                schedule.StaffUserId == staffUserId &&
                schedule.Status == StaffScheduleStatus.Scheduled &&
                schedule.StartTimeUtc < endTimeUtc &&
                startTimeUtc < schedule.EndTimeUtc);

        if (excludeScheduleId.HasValue)
        {
            query = query.Where(schedule => schedule.Id != excludeScheduleId.Value);
        }

        return query.AnyAsync(cancellationToken);
    }

    public async Task<T> WithStaffLockAsync<T>(
        Guid staffUserId,
        Func<User?, Task<T>> work,
        CancellationToken cancellationToken)
    {
        // Khóa hàng nhân viên trong transaction để chặn race condition kiểm tra trùng lịch và thay đổi trạng thái tài khoản.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var staffUser = await db.Users
            .FromSqlInterpolated($"SELECT * FROM [Users] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {staffUserId}")
            .SingleOrDefaultAsync(cancellationToken);

        var result = await work(staffUser);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task AddAsync(StaffSchedule schedule, CancellationToken cancellationToken)
    {
        await db.StaffSchedules.AddAsync(schedule, cancellationToken);
    }

    public async Task SaveAsync(AuditLog? auditLog, CancellationToken cancellationToken)
    {
        if (auditLog is not null)
        {
            db.AuditLogs.Add(auditLog);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AppException(
                "The staff schedule was modified concurrently. Please try again.",
                "STAFF_SCHEDULE_CONFLICT",
                StatusCodes.Status409Conflict);
        }
    }
}
