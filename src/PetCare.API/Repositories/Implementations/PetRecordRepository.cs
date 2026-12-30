using Microsoft.EntityFrameworkCore;
using PetCare.API.Data;
using PetCare.API.DTOs.Pets;
using PetCare.API.Entities;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Interfaces;

namespace PetCare.API.Repositories.Implementations;

public sealed class PetRecordRepository(PetCareDbContext db) : IPetRecordRepository
{
    private IQueryable<PetDocument> Documents(Guid owner, Guid petId) => db.PetDocuments
        .Where(item => item.PetId == petId && item.Pet.OwnerUserId == owner && item.Pet.DeletedAt == null);

    private IQueryable<PetVaccination> Vaccinations(Guid owner, Guid petId) => db.PetVaccinations
        .Where(item => item.PetId == petId && item.Pet.OwnerUserId == owner && item.Pet.DeletedAt == null);

    public Task<List<PetDocument>> DocumentsAsync(Guid owner, Guid petId, CancellationToken ct) => Documents(owner, petId)
        .AsNoTracking().OrderByDescending(item => item.UploadedAt).ThenBy(item => item.Id).ToListAsync(ct);

    public Task<PetDocument?> DocumentAsync(Guid owner, Guid petId, Guid id, bool includeContent, CancellationToken ct)
    {
        var query = Documents(owner, petId);
        if (includeContent) query = query.Include(item => item.Content);
        return query.SingleOrDefaultAsync(item => item.Id == id, ct);
    }

    public Task<PetDocumentFile?> DownloadAsync(Guid owner, Guid petId, Guid id, CancellationToken ct) => Documents(owner, petId)
        .AsNoTracking().Where(item => item.Id == id)
        .Select(item => new PetDocumentFile(item.Content.Bytes, item.ContentType, item.FileName)).SingleOrDefaultAsync(ct);

    public Task<List<PetVaccination>> VaccinationsAsync(Guid owner, Guid petId, CancellationToken ct) => Vaccinations(owner, petId)
        .AsNoTracking().OrderByDescending(item => item.AdministeredOn).ThenBy(item => item.Id).ToListAsync(ct);

    public Task<PetVaccination?> VaccinationAsync(Guid owner, Guid petId, Guid id, CancellationToken ct) =>
        Vaccinations(owner, petId).SingleOrDefaultAsync(item => item.Id == id, ct);

    public Task<List<PetDocument>> LinkedDocumentsAsync(Guid petId, Guid vaccinationId, CancellationToken ct) =>
        db.PetDocuments.Where(item => item.PetId == petId && item.VaccinationId == vaccinationId).ToListAsync(ct);

    public void Add(PetDocument document) => db.PetDocuments.Add(document);
    public void Add(PetVaccination vaccination) => db.PetVaccinations.Add(vaccination);
    public void Remove(PetDocument document) => db.PetDocuments.Remove(document);
    public void Remove(PetVaccination vaccination) => db.PetVaccinations.Remove(vaccination);

    public async Task SaveAsync(Pet pet, CancellationToken ct)
    {
        // A parent row update serializes quotas, soft deletion, vaccines and document writes.
        db.Entry(pet).Property(item => item.UpdatedAt).CurrentValue = DateTime.UtcNow;
        db.Entry(pet).Property(item => item.UpdatedAt).IsModified = true;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException)
        {
            throw new AppException("The pet records changed. Reload and try again.", "PET_RECORD_CHANGED", 409);
        }
    }
}
