using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetCare.API.Common;
using PetCare.API.DTOs.Users;
using PetCare.API.Enums;
using PetCare.API.Services.Implementations;

namespace PetCare.API.Controllers;

[ApiController]
[Route("api/accounts")]
public sealed class AccountsController(AccountService accounts) : ControllerBase
{
    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] AccountListRequest request, CancellationToken cancellationToken) =>
        Ok(ApiResponse<AccountPage>.Ok(await accounts.ListAsync(request, cancellationToken)));

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken) =>
        Ok(ApiResponse<AccountDetails>.Ok(await accounts.GetAsync(id, cancellationToken)));

    [Authorize(Roles = nameof(UserRole.Admin) + "," + nameof(UserRole.Manager))]
    [HttpPost]
    public async Task<IActionResult> Create(CreateAccountRequest request, CancellationToken cancellationToken)
    {
        var (actor, _) = JwtClaims.GetRequiredSession(User);
        var role = User.IsInRole(nameof(UserRole.Admin)) ? UserRole.Admin : UserRole.Manager;
        var account = await accounts.CreateInternalAsync(actor, role, request, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, ApiResponse<AccountDetails>.Ok(account));
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateProfileRequest request, CancellationToken cancellationToken)
    {
        var (actor, _) = JwtClaims.GetRequiredSession(User);
        return Ok(ApiResponse<AccountDetails>.Ok(await accounts.UpdateAsync(actor, id, request, cancellationToken)));
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPut("{id:guid}/status")]
    public async Task<IActionResult> SetStatus(Guid id, SetAccountStatusRequest request, CancellationToken cancellationToken)
    {
        var (actor, _) = JwtClaims.GetRequiredSession(User);
        return Ok(ApiResponse<AccountDetails>.Ok(await accounts.SetStatusAsync(actor, id, request.Status, cancellationToken)));
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpPost("{id:guid}/require-password-change")]
    public async Task<IActionResult> RequirePasswordChange(Guid id, CancellationToken cancellationToken)
    {
        var (actor, _) = JwtClaims.GetRequiredSession(User);
        return Ok(ApiResponse<AccountDetails>.Ok(await accounts.RequirePasswordChangeAsync(actor, id, cancellationToken)));
    }
}
