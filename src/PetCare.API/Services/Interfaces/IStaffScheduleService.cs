using PetCare.API.DTOs.Staff;
using PetCare.API.Enums;

namespace PetCare.API.Services.Interfaces;

public interface IStaffScheduleService
{
    Task<StaffSchedulePage> ListAsync(
        StaffScheduleListRequest request,
        CancellationToken cancellationToken);

    Task<StaffSchedulePage> ListMineAsync(
        Guid staffUserId,
        MyStaffScheduleListRequest request,
        CancellationToken cancellationToken);

    Task<StaffScheduleResponse> GetByIdAsync(
        Guid callerUserId,
        UserRole callerRole,
        Guid scheduleId,
        CancellationToken cancellationToken);

    Task<StaffScheduleResponse> CreateAsync(
        Guid actorUserId,
        CreateStaffScheduleRequest request,
        CancellationToken cancellationToken);

    Task<StaffScheduleResponse> UpdateAsync(
        Guid actorUserId,
        Guid scheduleId,
        UpdateStaffScheduleRequest request,
        CancellationToken cancellationToken);

    Task<StaffScheduleResponse> CancelAsync(
        Guid actorUserId,
        Guid scheduleId,
        CancelStaffScheduleRequest? request,
        CancellationToken cancellationToken);
}
