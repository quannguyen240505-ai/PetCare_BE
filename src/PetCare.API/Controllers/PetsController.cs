using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetCare.API.Common;
using PetCare.API.DTOs.Pets;
using PetCare.API.Enums;
using PetCare.API.Services.Implementations;

namespace PetCare.API.Controllers;

[ApiController]
[Authorize(Roles = nameof(UserRole.Customer))]
[Route("api/pets")]
public sealed class PetsController(PetService pets, PetPhotoService photos) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var (owner, _) = JwtClaims.GetRequiredSession(User);
        return Ok(ApiResponse<IReadOnlyList<PetResponse>>.Ok(await pets.ListAsync(owner, cancellationToken)));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var (owner, _) = JwtClaims.GetRequiredSession(User);
        return Ok(ApiResponse<PetResponse>.Ok(await pets.GetAsync(owner, id, cancellationToken)));
    }

    [HttpPost]
    public async Task<IActionResult> Create(PetWriteRequest request, CancellationToken cancellationToken)
    {
        var (owner, _) = JwtClaims.GetRequiredSession(User);
        var pet = await pets.CreateAsync(owner, request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = pet.Id }, ApiResponse<PetResponse>.Ok(pet));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, PetWriteRequest request, CancellationToken cancellationToken)
    {
        var (owner, _) = JwtClaims.GetRequiredSession(User);
        return Ok(ApiResponse<PetResponse>.Ok(await pets.UpdateAsync(owner, id, request, cancellationToken)));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var (owner, _) = JwtClaims.GetRequiredSession(User);
        await pets.DeleteAsync(owner, id, cancellationToken);
        return Ok(ApiResponse<object?>.Ok(null));
    }

    [HttpPost("{id:guid}/photo")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 5 * 1024 * 1024)]
    public async Task<IActionResult> UploadPhoto(
        Guid id,
        [FromForm] IFormFile file,
        CancellationToken cancellationToken)
    {
        var (owner, _) = JwtClaims.GetRequiredSession(User);

        var pet = await photos.UploadAsync(
            owner, id, file, cancellationToken);

        return Ok(ApiResponse<PetResponse>.Ok(pet));
    }

    [HttpGet("{id:guid}/photo")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetPhoto(
        Guid id,
        CancellationToken cancellationToken)
    {
        var (owner, _) = JwtClaims.GetRequiredSession(User);

        var content = await photos.ReadAsync(
            owner, id, cancellationToken);

        return File(content, "image/webp");
    }

    [HttpDelete("{id:guid}/photo")]
    public async Task<IActionResult> DeletePhoto(
        Guid id,
        CancellationToken cancellationToken)
    {
        var (owner, _) = JwtClaims.GetRequiredSession(User);

        var pet = await photos.DeleteAsync(
            owner, id, cancellationToken);

        return Ok(ApiResponse<PetResponse>.Ok(pet));
    }

}
