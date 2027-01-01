using System.Text.Json;
using PetCare.API.DTOs.Staff;
using PetCare.API.Entities;
using PetCare.API.Enums;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Interfaces;
using PetCare.API.Services.Interfaces;

namespace PetCare.API.Services.Implementations;

public sealed class StaffSkillService(
    IUserRepository users,
    IStaffSkillRepository skills) : IStaffSkillService
{
    public async Task<IReadOnlyList<StaffSkillResponse>> ListByStaffAsync(
        Guid callerUserId,
        UserRole callerRole,
        Guid staffId,
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        if (callerRole == UserRole.Staff)
        {
            // Kiểm tra ownership trước khi truy vấn DB để tránh lộ thông tin tồn tại của nhân viên khác.
            if (callerUserId != staffId)
            {
                throw Forbidden();
            }
        }
        else if (callerRole != UserRole.Manager)
        {
            throw Forbidden();
        }

        var staffUser = await users.GetByIdAsync(staffId, cancellationToken);
        ValidateStaffAccount(staffUser, requireActive: false);

        var rows = await skills.ListByStaffAsync(staffId, includeInactive, cancellationToken);
        return rows
            .Select(skill => StaffSkillResponse.FromEntity(skill, staffUser!.FullName))
            .ToArray();
    }

    public async Task<StaffSkillResponse> AssignAsync(
        Guid actorUserId,
        Guid staffId,
        AssignStaffSkillRequest request,
        CancellationToken cancellationToken)
    {
        if (!StaffSkillCodeExtensions.TryParseCanonical(request.SkillCode, out var skillCode))
        {
            throw new AppException(
                "Invalid staff skill code.",
                "INVALID_STAFF_SKILL",
                StatusCodes.Status400BadRequest);
        }

        var notes = CleanOptionalText(request.Notes);

        return await skills.WithStaffLockAsync(staffId, async staffUser =>
        {
            ValidateStaffAccount(staffUser, requireActive: true);

            if (await skills.ExistsActiveSkillAsync(staffId, skillCode, cancellationToken))
            {
                throw new AppException(
                    "The staff member already has this active skill.",
                    "STAFF_SKILL_ALREADY_EXISTS",
                    StatusCodes.Status409Conflict);
            }

            var now = DateTime.UtcNow;
            var skill = new StaffSkill
            {
                Id = Guid.NewGuid(),
                StaffUserId = staffId,
                SkillCode = skillCode,
                IsActive = true,
                Notes = notes,
                AssignedByUserId = actorUserId,
                AssignedAt = now,
                CreatedAt = now,
                UpdatedAt = now
            };

            await skills.AddAsync(skill, cancellationToken);

            var audit = new AuditLog
            {
                Id = Guid.NewGuid(),
                ActorUserId = actorUserId,
                Action = "STAFF_SKILL_ASSIGNED",
                EntityType = nameof(StaffSkill),
                EntityId = skill.Id,
                NewValues = JsonSerializer.Serialize(new
                {
                    staffId,
                    skillCode = skillCode.ToCanonicalCode(),
                    isActive = true
                }),
                CreatedAt = now
            };

            await skills.SaveAsync(audit, cancellationToken);
            return StaffSkillResponse.FromEntity(skill, staffUser!.FullName);
        }, cancellationToken);
    }

    public async Task<StaffSkillResponse> DeactivateAsync(
        Guid actorUserId,
        Guid staffId,
        Guid skillId,
        CancellationToken cancellationToken)
    {
        return await skills.WithStaffLockAsync(staffId, async staffUser =>
        {
            ValidateStaffAccount(staffUser, requireActive: false);

            var skill = await skills.GetByIdAsync(staffId, skillId, trackChanges: true, cancellationToken);
            if (skill is null)
            {
                throw new AppException(
                    "Staff skill not found.",
                    "STAFF_SKILL_NOT_FOUND",
                    StatusCodes.Status404NotFound);
            }

            if (!skill.IsActive)
            {
                throw new AppException(
                    "Staff skill is already inactive.",
                    "STAFF_SKILL_ALREADY_INACTIVE",
                    StatusCodes.Status409Conflict);
            }

            var now = DateTime.UtcNow;
            skill.IsActive = false;
            skill.DeactivatedByUserId = actorUserId;
            skill.DeactivatedAt = now;
            skill.UpdatedAt = now;

            var audit = new AuditLog
            {
                Id = Guid.NewGuid(),
                ActorUserId = actorUserId,
                Action = "STAFF_SKILL_DEACTIVATED",
                EntityType = nameof(StaffSkill),
                EntityId = skill.Id,
                OldValues = JsonSerializer.Serialize(new
                {
                    staffId,
                    skillCode = skill.SkillCode.ToCanonicalCode(),
                    isActive = true
                }),
                NewValues = JsonSerializer.Serialize(new
                {
                    staffId,
                    skillCode = skill.SkillCode.ToCanonicalCode(),
                    isActive = false
                }),
                CreatedAt = now
            };

            await skills.SaveAsync(audit, cancellationToken);
            return StaffSkillResponse.FromEntity(skill, staffUser!.FullName);
        }, cancellationToken);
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

    private static string? CleanOptionalText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static AppException Forbidden() =>
        new("Access is forbidden.", "FORBIDDEN", StatusCodes.Status403Forbidden);
}
