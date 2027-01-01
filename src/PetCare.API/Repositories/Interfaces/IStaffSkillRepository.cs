using PetCare.API.Entities;
using PetCare.API.Enums;

namespace PetCare.API.Repositories.Interfaces;

public interface IStaffSkillRepository
{
    Task<IReadOnlyList<StaffSkill>> ListByStaffAsync(
        Guid staffUserId,
        bool includeInactive,
        CancellationToken cancellationToken);

    Task<StaffSkill?> GetByIdAsync(
        Guid staffUserId,
        Guid skillId,
        bool trackChanges,
        CancellationToken cancellationToken);

    Task<bool> ExistsActiveSkillAsync(
        Guid staffUserId,
        StaffSkillCode skillCode,
        CancellationToken cancellationToken);

    Task<T> WithStaffLockAsync<T>(
        Guid staffUserId,
        Func<User?, Task<T>> work,
        CancellationToken cancellationToken);

    Task AddAsync(StaffSkill skill, CancellationToken cancellationToken);

    Task SaveAsync(AuditLog? auditLog, CancellationToken cancellationToken);
}
