using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using PetCare.API.Common;
using PetCare.API.DTOs.Pets;
using PetCare.API.Enums;
using PetCare.API.Services.Implementations;

namespace PetCare.API.Controllers;

[ApiController]
[Authorize(Roles = nameof(UserRole.Customer))]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/pets/{petId:guid}")]
public sealed class PetRecordsController(PetRecordService service) : ControllerBase
{
    private const string VersionHeader = "X-Record-Version";
    private Guid Owner => JwtClaims.GetRequiredSession(User).UserId;

    [HttpGet("documents")]
    public async Task<IActionResult> Documents(Guid petId, CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<PetDocumentResponse>>.Ok(await service.ListDocumentsAsync(Owner, petId, ct)));

    [HttpPost("documents")]
    [Consumes("multipart/form-data")]
    [EnableRateLimiting("PetDocumentTransfer")]
    [RequestSizeLimit(PetDocumentProcessor.MaxMultipartBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PetDocumentProcessor.MaxBytes)]
    public async Task<IActionResult> AddDocument(Guid petId, [FromForm] PetDocumentUpload request, CancellationToken ct)
    {
        var document = await service.AddDocumentAsync(Owner, petId, request, ct);
        return CreatedAtAction(nameof(Download), new { petId, id = document.Id }, ApiResponse<PetDocumentResponse>.Ok(document));
    }

    [HttpGet("documents/{id:guid}/content")]
    [EnableRateLimiting("PetDocumentTransfer")]
    public async Task<IActionResult> Download(Guid petId, Guid id, CancellationToken ct)
    {
        var file = await service.DownloadAsync(Owner, petId, id, ct);
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "sandbox; default-src 'none'";
        return File(file.Bytes, file.ContentType, file.FileName);
    }

    [HttpPut("documents/{id:guid}")]
    public async Task<IActionResult> EditDocument(Guid petId, Guid id, [FromHeader(Name = VersionHeader)] string? version,
        PetDocumentMetadata request, CancellationToken ct) =>
        Ok(ApiResponse<PetDocumentResponse>.Ok(await service.EditDocumentAsync(Owner, petId, id, version, request, ct)));

    [HttpPut("documents/{id:guid}/content")]
    [Consumes("multipart/form-data")]
    [EnableRateLimiting("PetDocumentTransfer")]
    [RequestSizeLimit(PetDocumentProcessor.MaxMultipartBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = PetDocumentProcessor.MaxBytes)]
    public async Task<IActionResult> ReplaceFile(Guid petId, Guid id, [FromHeader(Name = VersionHeader)] string? version,
        [FromForm] IFormFile file, CancellationToken ct) =>
        Ok(ApiResponse<PetDocumentResponse>.Ok(await service.ReplaceFileAsync(Owner, petId, id, version, file, ct)));

    [HttpDelete("documents/{id:guid}")]
    public async Task<IActionResult> DeleteDocument(Guid petId, Guid id, [FromHeader(Name = VersionHeader)] string? version, CancellationToken ct)
    {
        await service.DeleteDocumentAsync(Owner, petId, id, version, ct);
        return Ok(ApiResponse<object?>.Ok(null));
    }

    [HttpGet("vaccinations")]
    public async Task<IActionResult> Vaccinations(Guid petId, CancellationToken ct) =>
        Ok(ApiResponse<IReadOnlyList<PetVaccinationResponse>>.Ok(await service.ListVaccinationsAsync(Owner, petId, ct)));

    [HttpPost("vaccinations")]
    public async Task<IActionResult> AddVaccination(Guid petId, PetVaccinationWrite request, CancellationToken ct) =>
        StatusCode(201, ApiResponse<PetVaccinationResponse>.Ok(await service.AddVaccinationAsync(Owner, petId, request, ct)));

    [HttpPut("vaccinations/{id:guid}")]
    public async Task<IActionResult> EditVaccination(Guid petId, Guid id, [FromHeader(Name = VersionHeader)] string? version,
        PetVaccinationWrite request, CancellationToken ct) =>
        Ok(ApiResponse<PetVaccinationResponse>.Ok(await service.EditVaccinationAsync(Owner, petId, id, version, request, ct)));

    [HttpDelete("vaccinations/{id:guid}")]
    public async Task<IActionResult> DeleteVaccination(Guid petId, Guid id, [FromHeader(Name = VersionHeader)] string? version, CancellationToken ct)
    {
        await service.DeleteVaccinationAsync(Owner, petId, id, version, ct);
        return Ok(ApiResponse<object?>.Ok(null));
    }
}
