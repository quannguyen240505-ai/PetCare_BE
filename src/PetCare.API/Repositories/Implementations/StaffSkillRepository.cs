using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using PetCare.API.Data;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Interfaces;

namespace PetCare.API.Repositories.Implementations;

public sealed class StaffSkillRepository(PetCareDbContext db) : IStaffSkillRepository
{
    public async Task<IReadOnlyList<StaffSkill>> ListByStaffAsync(
        Guid staffUserId,
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        var query = db.StaffSkills
            .AsNoTracking()
            .Include(skill => skill.StaffUser)
            .Where(skill => skill.StaffUserId == staffUserId);

        if (!includeInactive)
        {
            query = query.Where(skill => skill.IsActive);
        }

        return await query
            .OrderByDescending(skill => skill.IsActive)
            .ThenBy(skill => skill.SkillCode)
            .ThenByDescending(skill => skill.AssignedAt)
            .ThenBy(skill => skill.Id)
            .ToListAsync(cancellationToken);
    }

    public Task<StaffSkill?> GetByIdAsync(
        Guid staffUserId,
        Guid skillId,
        bool trackChanges,
        CancellationToken cancellationToken)
    {
        var query = trackChanges ? db.StaffSkills : db.StaffSkills.AsNoTracking();
        return query
            .Include(skill => skill.StaffUser)
            .SingleOrDefaultAsync(
                skill => skill.Id == skillId && skill.StaffUserId == staffUserId,
                cancellationToken);
    }

    public Task<bool> ExistsActiveSkillAsync(
        Guid staffUserId,
        StaffSkillCode skillCode,
        CancellationToken cancellationToken) =>
        db.StaffSkills
            .AsNoTracking()
            .AnyAsync(
                skill => skill.StaffUserId == staffUserId &&
                         skill.SkillCode == skillCode &&
                         skill.IsActive,
                cancellationToken);

    public async Task<T> WithStaffLockAsync<T>(
        Guid staffUserId,
        Func<User?, Task<T>> work,
        CancellationToken cancellationToken)
    {
        // Khóa hàng nhân viên trong transaction để tuần tự hóa các thao tác gán/vô hiệu hóa kỹ năng đồng thời.
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var staffUser = await db.Users
            .FromSqlInterpolated($"SELECT * FROM [Users] WITH (UPDLOCK, HOLDLOCK) WHERE [Id] = {staffUserId}")
            .SingleOrDefaultAsync(cancellationToken);

        var result = await work(staffUser);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }

    public async Task AddAsync(StaffSkill skill, CancellationToken cancellationToken)
    {
        await db.StaffSkills.AddAsync(skill, cancellationToken);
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
                "The staff skill record was modified concurrently. Please try again.",
                "STAFF_SKILL_CONFLICT",
                StatusCodes.Status409Conflict);
        }
        catch (DbUpdateException error) when (error.InnerException is SqlException { Number: 2601 or 2627 })
        {
            throw new AppException(
                "The staff member already has this active skill.",
                "STAFF_SKILL_ALREADY_EXISTS",
                StatusCodes.Status409Conflict);
        }
    }
}
