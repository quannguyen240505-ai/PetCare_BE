using PetCare.API.DTOs.Pets;
using PetCare.API.Entities;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Interfaces;

namespace PetCare.API.Services.Implementations;

public sealed class PetRecordService(IPetRepository pets, IPetRecordRepository records, PetDocumentProcessor files)
{
    public async Task<IReadOnlyList<PetDocumentResponse>> ListDocumentsAsync(Guid owner, Guid petId, CancellationToken ct)
    {
        await RequirePet(owner, petId, ct);
        return (await records.DocumentsAsync(owner, petId, ct)).Select(PetDocumentResponse.FromEntity).ToArray();
    }

    public async Task<PetDocumentFile> DownloadAsync(Guid owner, Guid petId, Guid id, CancellationToken ct)
    {
        await RequirePet(owner, petId, ct);
        return await records.DownloadAsync(owner, petId, id, ct) ?? throw DocumentNotFound();
    }

    public async Task<PetDocumentResponse> AddDocumentAsync(Guid owner, Guid petId, PetDocumentUpload request, CancellationToken ct)
    {
        var pet = await RequirePet(owner, petId, ct);
        await ValidateDocument(owner, petId, request, ct);
        if ((await records.DocumentsAsync(owner, petId, ct)).Count >= 12)
            throw new AppException("This pet already has 12 documents.", "PET_DOCUMENT_LIMIT", 409);
        var file = await files.ProcessAsync(request.File, ct);
        var now = DateTime.UtcNow;
        var document = new PetDocument
        {
            Id = Guid.NewGuid(), PetId = petId, UploadedAt = now, UpdatedAt = now,
            Content = new PetDocumentContent { Bytes = file.Bytes }
        };
        ApplyMetadata(document, request);
        ApplyFile(document, file);
        records.Add(document);
        await records.SaveAsync(pet, ct);
        return PetDocumentResponse.FromEntity(document);
    }

    public async Task<PetDocumentResponse> EditDocumentAsync(Guid owner, Guid petId, Guid id, string? version,
        PetDocumentMetadata request, CancellationToken ct)
    {
        var pet = await RequirePet(owner, petId, ct);
        var document = await RequireDocument(owner, petId, id, false, ct);
        CheckVersion(document.RowVersion, version);
        await ValidateDocument(owner, petId, request, ct);
        ApplyMetadata(document, request);
        await records.SaveAsync(pet, ct);
        return PetDocumentResponse.FromEntity(document);
    }

    public async Task<PetDocumentResponse> ReplaceFileAsync(Guid owner, Guid petId, Guid id, string? version,
        IFormFile file, CancellationToken ct)
    {
        var pet = await RequirePet(owner, petId, ct);
        var document = await RequireDocument(owner, petId, id, true, ct);
        CheckVersion(document.RowVersion, version);
        var validated = await files.ProcessAsync(file, ct);
        ApplyFile(document, validated);
        document.Content.Bytes = validated.Bytes;
        document.UploadedAt = document.UpdatedAt = DateTime.UtcNow;
        await records.SaveAsync(pet, ct);
        return PetDocumentResponse.FromEntity(document);
    }

    public async Task DeleteDocumentAsync(Guid owner, Guid petId, Guid id, string? version, CancellationToken ct)
    {
        var pet = await RequirePet(owner, petId, ct);
        var document = await RequireDocument(owner, petId, id, false, ct);
        CheckVersion(document.RowVersion, version);
        records.Remove(document);
        await records.SaveAsync(pet, ct);
    }

    public async Task<IReadOnlyList<PetVaccinationResponse>> ListVaccinationsAsync(Guid owner, Guid petId, CancellationToken ct)
    {
        await RequirePet(owner, petId, ct);
        return (await records.VaccinationsAsync(owner, petId, ct)).Select(PetVaccinationResponse.FromEntity).ToArray();
    }

    public async Task<PetVaccinationResponse> AddVaccinationAsync(Guid owner, Guid petId, PetVaccinationWrite request, CancellationToken ct)
    {
        var pet = await RequirePet(owner, petId, ct);
        if ((await records.VaccinationsAsync(owner, petId, ct)).Count >= 100)
            throw new AppException("This pet already has 100 vaccinations.", "PET_VACCINATION_LIMIT", 409);
        var vaccination = new PetVaccination { Id = Guid.NewGuid(), PetId = petId };
        ApplyVaccination(vaccination, request);
        records.Add(vaccination);
        await records.SaveAsync(pet, ct);
        return PetVaccinationResponse.FromEntity(vaccination);
    }

    public async Task<PetVaccinationResponse> EditVaccinationAsync(Guid owner, Guid petId, Guid id, string? version,
        PetVaccinationWrite request, CancellationToken ct)
    {
        var pet = await RequirePet(owner, petId, ct);
        var vaccination = await RequireVaccination(owner, petId, id, ct);
        CheckVersion(vaccination.RowVersion, version);
        ApplyVaccination(vaccination, request);
        await records.SaveAsync(pet, ct);
        return PetVaccinationResponse.FromEntity(vaccination);
    }

    public async Task DeleteVaccinationAsync(Guid owner, Guid petId, Guid id, string? version, CancellationToken ct)
    {
        var pet = await RequirePet(owner, petId, ct);
        var vaccination = await RequireVaccination(owner, petId, id, ct);
        CheckVersion(vaccination.RowVersion, version);
        foreach (var document in await records.LinkedDocumentsAsync(petId, id, ct))
        {
            document.VaccinationId = null;
            document.UpdatedAt = DateTime.UtcNow;
        }
        records.Remove(vaccination);
        await records.SaveAsync(pet, ct);
    }

    private async Task<Pet> RequirePet(Guid owner, Guid id, CancellationToken ct) => await pets.GetOwnedAsync(owner, id, ct)
        ?? throw new AppException("Pet not found.", "PET_NOT_FOUND", 404);

    private async Task<PetDocument> RequireDocument(Guid owner, Guid petId, Guid id, bool content, CancellationToken ct) =>
        await records.DocumentAsync(owner, petId, id, content, ct) ?? throw DocumentNotFound();

    private async Task<PetVaccination> RequireVaccination(Guid owner, Guid petId, Guid id, CancellationToken ct) =>
        await records.VaccinationAsync(owner, petId, id, ct)
        ?? throw new AppException("Vaccination not found.", "PET_VACCINATION_NOT_FOUND", 404);

    private async Task ValidateDocument(Guid owner, Guid petId, PetDocumentMetadata request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Title)) throw new AppException("Document title is required.", "INVALID_PET_DOCUMENT");
        if (request.VaccinationId is { } id && (request.Kind != "VaccinationCertificate" ||
            await records.VaccinationAsync(owner, petId, id, ct) is null))
            throw new AppException("The certificate must reference a vaccination of this pet.", "INVALID_PET_DOCUMENT");
    }

    private static void ApplyMetadata(PetDocument document, PetDocumentMetadata request)
    {
        document.Title = request.Title.Trim();
        document.Kind = request.Kind;
        document.VaccinationId = request.VaccinationId;
        document.UpdatedAt = DateTime.UtcNow;
    }

    private static void ApplyFile(PetDocument document, PetDocumentFile file)
    {
        document.ContentType = file.ContentType;
        document.FileName = file.FileName;
        document.SizeBytes = file.Bytes.Length;
    }

    private static void ApplyVaccination(PetVaccination vaccination, PetVaccinationWrite request)
    {
        if (string.IsNullOrWhiteSpace(request.VaccineName) || request.AdministeredOn is not { } administered ||
            administered > DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7)) || request.NextDueOn <= administered)
            throw new AppException("Provide a vaccine and valid administration and next due dates.", "INVALID_PET_VACCINATION");
        vaccination.VaccineName = request.VaccineName.Trim();
        vaccination.AdministeredOn = administered;
        vaccination.NextDueOn = request.NextDueOn;
        vaccination.Provider = Clean(request.Provider);
        vaccination.Notes = Clean(request.Notes);
    }

    private static void CheckVersion(byte[] current, string? provided)
    {
        if (string.IsNullOrEmpty(provided)) throw new AppException("A record version is required.", "PET_RECORD_VERSION_REQUIRED");
        if (!string.Equals(provided, Convert.ToBase64String(current), StringComparison.Ordinal))
            throw new AppException("The pet records changed. Reload and try again.", "PET_RECORD_CHANGED", 409);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    private static AppException DocumentNotFound() => new("Document not found.", "PET_DOCUMENT_NOT_FOUND", 404);
}
