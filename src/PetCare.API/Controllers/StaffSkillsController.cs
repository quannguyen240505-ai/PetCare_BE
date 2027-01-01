using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetCare.API.Common;
using PetCare.API.DTOs.Staff;
using PetCare.API.Enums;
using PetCare.API.Services.Interfaces;

namespace PetCare.API.Controllers;

[ApiController]
[Route("api/staff")]
public sealed class StaffSkillsController(IStaffSkillService staffSkills) : ControllerBase
{
    [Authorize(Roles = nameof(UserRole.Staff))]
    [HttpGet("me/skills")]
    public async Task<IActionResult> GetMySkills(
        [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var (callerId, _) = JwtClaims.GetRequiredSession(User);
        var result = await staffSkills.ListByStaffAsync(
            callerId,
            UserRole.Staff,
            callerId,
            includeInactive,
            cancellationToken);

        return Ok(ApiResponse<IReadOnlyList<StaffSkillResponse>>.Ok(result));
    }

    [Authorize(Policy = "StaffOrManager")]
    [HttpGet("{staffId:guid}/skills")]
    public async Task<IActionResult> GetByStaff(
        Guid staffId,
        [FromQuery] bool includeInactive = false,
        CancellationToken cancellationToken = default)
    {
        var (callerId, _) = JwtClaims.GetRequiredSession(User);
        var callerRole = User.IsInRole(nameof(UserRole.Manager)) ? UserRole.Manager : UserRole.Staff;
        var result = await staffSkills.ListByStaffAsync(
            callerId,
            callerRole,
            staffId,
            includeInactive,
            cancellationToken);

        return Ok(ApiResponse<IReadOnlyList<StaffSkillResponse>>.Ok(result));
    }

    [Authorize(Roles = nameof(UserRole.Manager))]
    [HttpPost("{staffId:guid}/skills")]
    public async Task<IActionResult> Assign(
        Guid staffId,
        AssignStaffSkillRequest request,
        CancellationToken cancellationToken)
    {
        var (actorId, _) = JwtClaims.GetRequiredSession(User);
        var result = await staffSkills.AssignAsync(actorId, staffId, request, cancellationToken);

        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<StaffSkillResponse>.Ok(result, "Staff skill assigned successfully."));
    }

    [Authorize(Roles = nameof(UserRole.Manager))]
    [HttpDelete("{staffId:guid}/skills/{skillId:guid}")]
    public async Task<IActionResult> Deactivate(
        Guid staffId,
        Guid skillId,
        CancellationToken cancellationToken)
    {
        var (actorId, _) = JwtClaims.GetRequiredSession(User);
        var result = await staffSkills.DeactivateAsync(actorId, staffId, skillId, cancellationToken);

        return Ok(ApiResponse<StaffSkillResponse>.Ok(result, "Staff skill deactivated successfully."));
    }
}
