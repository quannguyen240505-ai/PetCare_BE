using PetCare.API.DTOs.Staff;
using PetCare.API.Enums;

namespace PetCare.API.Services.Interfaces;

public interface IStaffSkillService
{
    Task<IReadOnlyList<StaffSkillResponse>> ListByStaffAsync(
        Guid callerUserId,
        UserRole callerRole,
        Guid staffId,
        bool includeInactive,
        CancellationToken cancellationToken);

    Task<StaffSkillResponse> AssignAsync(
        Guid actorUserId,
        Guid staffId,
        AssignStaffSkillRequest request,
        CancellationToken cancellationToken);

    Task<StaffSkillResponse> DeactivateAsync(
        Guid actorUserId,
        Guid staffId,
        Guid skillId,
        CancellationToken cancellationToken);
}
