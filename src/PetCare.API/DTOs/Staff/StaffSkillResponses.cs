using PetCare.API.Common;
using PetCare.API.Entities;
using PetCare.API.Enums;

namespace PetCare.API.DTOs.Staff;

public sealed record StaffSkillResponse(
    Guid Id,
    Guid StaffId,
    string StaffFullName,
    string SkillCode,
    bool IsActive,
    string? Notes,
    Guid AssignedByUserId,
    DateTime AssignedAtUtc,
    DateTimeOffset AssignedAtLocal,
    Guid? DeactivatedByUserId,
    DateTime? DeactivatedAtUtc,
    DateTimeOffset? DeactivatedAtLocal,
    string TimeZone,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static StaffSkillResponse FromEntity(StaffSkill skill, string staffFullName) => new(
        skill.Id,
        skill.StaffUserId,
        staffFullName,
        skill.SkillCode.ToCanonicalCode(),
        skill.IsActive,
        skill.Notes,
        skill.AssignedByUserId,
        skill.AssignedAt,
        VietnamTime.ToVietnamTime(skill.AssignedAt),
        skill.DeactivatedByUserId,
        skill.DeactivatedAt,
        VietnamTime.ToVietnamTime(skill.DeactivatedAt),
        VietnamTime.IanaTimeZoneId,
        skill.CreatedAt,
        skill.UpdatedAt);
}
