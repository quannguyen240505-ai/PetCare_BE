using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetCare.API.Common;
using PetCare.API.DTOs.Staff;
using PetCare.API.Enums;
using PetCare.API.Services.Interfaces;

namespace PetCare.API.Controllers;

[ApiController]
[Route("api/staff-schedules")]
public sealed class StaffSchedulesController(IStaffScheduleService staffSchedules) : ControllerBase
{
    [Authorize(Roles = nameof(UserRole.Manager))]
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] StaffScheduleListRequest request,
        CancellationToken cancellationToken)
    {
        var result = await staffSchedules.ListAsync(request, cancellationToken);
        return Ok(ApiResponse<StaffSchedulePage>.Ok(result));
    }

    [Authorize(Roles = nameof(UserRole.Staff))]
    [HttpGet("me")]
    public async Task<IActionResult> ListMine(
        [FromQuery] MyStaffScheduleListRequest request,
        CancellationToken cancellationToken)
    {
        var (staffId, _) = JwtClaims.GetRequiredSession(User);
        var result = await staffSchedules.ListMineAsync(staffId, request, cancellationToken);
        return Ok(ApiResponse<StaffSchedulePage>.Ok(result));
    }

    [Authorize(Policy = "StaffOrManager")]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(
        Guid id,
        CancellationToken cancellationToken)
    {
        var (callerId, _) = JwtClaims.GetRequiredSession(User);
        var callerRole = User.IsInRole(nameof(UserRole.Manager)) ? UserRole.Manager : UserRole.Staff;
        var result = await staffSchedules.GetByIdAsync(callerId, callerRole, id, cancellationToken);
        return Ok(ApiResponse<StaffScheduleResponse>.Ok(result));
    }

    [Authorize(Roles = nameof(UserRole.Manager))]
    [HttpPost]
    public async Task<IActionResult> Create(
        CreateStaffScheduleRequest request,
        CancellationToken cancellationToken)
    {
        var (actorId, _) = JwtClaims.GetRequiredSession(User);
        var result = await staffSchedules.CreateAsync(actorId, request, cancellationToken);

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<StaffScheduleResponse>.Ok(result, "Staff schedule created successfully."));
    }

    [Authorize(Roles = nameof(UserRole.Manager))]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id,
        UpdateStaffScheduleRequest request,
        CancellationToken cancellationToken)
    {
        var (actorId, _) = JwtClaims.GetRequiredSession(User);
        var result = await staffSchedules.UpdateAsync(actorId, id, request, cancellationToken);

        return Ok(ApiResponse<StaffScheduleResponse>.Ok(result, "Staff schedule updated successfully."));
    }

    [Authorize(Roles = nameof(UserRole.Manager))]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Cancel(
        Guid id,
        [FromQuery] CancelStaffScheduleRequest request,
        CancellationToken cancellationToken)
    {
        var (actorId, _) = JwtClaims.GetRequiredSession(User);
        var result = await staffSchedules.CancelAsync(actorId, id, request, cancellationToken);

        return Ok(ApiResponse<StaffScheduleResponse>.Ok(result, "Staff schedule cancelled successfully."));
    }
}
