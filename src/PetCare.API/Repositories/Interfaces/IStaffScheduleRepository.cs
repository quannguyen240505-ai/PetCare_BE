using PetCare.API.Entities;
using PetCare.API.Enums;

namespace PetCare.API.Repositories.Interfaces;

public interface IStaffScheduleRepository
{
    Task<(IReadOnlyList<StaffSchedule> Items, int Total)> ListAsync(
        Guid? staffUserId,
        DateTime? fromUtc,
        DateTime? toUtc,
        StaffScheduleStatus? status,
        StaffShiftType? shiftType,
        int page,
        int pageSize,
        CancellationToken cancellationToken);

    Task<StaffSchedule?> GetByIdAsync(
        Guid scheduleId,
        bool trackChanges,
        CancellationToken cancellationToken);

    Task<Guid?> GetStaffUserIdByScheduleIdAsync(
        Guid scheduleId,
        CancellationToken cancellationToken);

    Task<bool> HasOverlapAsync(
        Guid staffUserId,
        DateTime startTimeUtc,
        DateTime endTimeUtc,
        Guid? excludeScheduleId,
        CancellationToken cancellationToken);

    Task<T> WithStaffLockAsync<T>(
        Guid staffUserId,
        Func<User?, Task<T>> work,
        CancellationToken cancellationToken);

    Task AddAsync(StaffSchedule schedule, CancellationToken cancellationToken);

    Task SaveAsync(AuditLog? auditLog, CancellationToken cancellationToken);
}
