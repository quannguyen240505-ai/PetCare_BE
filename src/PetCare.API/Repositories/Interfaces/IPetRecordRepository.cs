using PetCare.API.DTOs.Pets;
using PetCare.API.Entities;

namespace PetCare.API.Repositories.Interfaces;

public interface IPetRecordRepository
{
    Task<List<PetDocument>> DocumentsAsync(Guid owner, Guid petId, CancellationToken ct);
    Task<PetDocument?> DocumentAsync(Guid owner, Guid petId, Guid id, bool includeContent, CancellationToken ct);
    Task<PetDocumentFile?> DownloadAsync(Guid owner, Guid petId, Guid id, CancellationToken ct);
    Task<List<PetVaccination>> VaccinationsAsync(Guid owner, Guid petId, CancellationToken ct);
    Task<PetVaccination?> VaccinationAsync(Guid owner, Guid petId, Guid id, CancellationToken ct);
    Task<List<PetDocument>> LinkedDocumentsAsync(Guid petId, Guid vaccinationId, CancellationToken ct);
    void Add(PetDocument document);
    void Add(PetVaccination vaccination);
    void Remove(PetDocument document);
    void Remove(PetVaccination vaccination);
    Task SaveAsync(Pet pet, CancellationToken ct);
}
