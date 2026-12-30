using Microsoft.EntityFrameworkCore;
using PetCare.API.DTOs.Pets;
using PetCare.API.Entities;
using PetCare.API.Repositories.Interfaces;

namespace PetCare.IntegrationTests.Infrastructure;

internal sealed class TestPetRecordRepository(TestPetRepository pets) : IPetRecordRepository
{
    private readonly List<PetDocument> documents = [];
    private readonly List<PetVaccination> vaccinations = [];
    private readonly List<Action> pending = [];
    private int version;
    public bool FailSave { get; set; }
    private bool Owns(Guid owner, Guid pet) => pets.Pets.Any(item => item.Id == pet && item.OwnerUserId == owner && item.DeletedAt is null);

    public Task<List<PetDocument>> DocumentsAsync(Guid owner, Guid petId, CancellationToken ct) =>
        Task.FromResult(documents.Where(d => d.PetId == petId && Owns(owner, petId)).ToList());
    public Task<PetDocument?> DocumentAsync(Guid owner, Guid petId, Guid id, bool includeContent, CancellationToken ct) =>
        Task.FromResult(documents.SingleOrDefault(d => d.PetId == petId && d.Id == id && Owns(owner, petId)));
    public async Task<PetDocumentFile?> DownloadAsync(Guid owner, Guid petId, Guid id, CancellationToken ct) =>
        await DocumentAsync(owner, petId, id, true, ct) is { } d ? new(d.Content.Bytes, d.ContentType, d.FileName) : null;
    public Task<List<PetVaccination>> VaccinationsAsync(Guid owner, Guid petId, CancellationToken ct) =>
        Task.FromResult(vaccinations.Where(v => v.PetId == petId && Owns(owner, petId)).ToList());
    public Task<PetVaccination?> VaccinationAsync(Guid owner, Guid petId, Guid id, CancellationToken ct) =>
        Task.FromResult(vaccinations.SingleOrDefault(v => v.PetId == petId && v.Id == id && Owns(owner, petId)));
    public Task<List<PetDocument>> LinkedDocumentsAsync(Guid petId, Guid vaccinationId, CancellationToken ct) =>
        Task.FromResult(documents.Where(d => d.PetId == petId && d.VaccinationId == vaccinationId).ToList());
    public void Add(PetDocument document) => pending.Add(() => documents.Add(document));
    public void Add(PetVaccination vaccination) => pending.Add(() => vaccinations.Add(vaccination));
    public void Remove(PetDocument document) => pending.Add(() => documents.Remove(document));
    public void Remove(PetVaccination vaccination) => pending.Add(() => vaccinations.Remove(vaccination));

    public Task SaveAsync(Pet pet, CancellationToken ct)
    {
        if (FailSave)
        {
            pending.Clear();
            throw new DbUpdateException("Simulated datastore failure");
        }
        foreach (var change in pending) change();
        pending.Clear();
        var current = BitConverter.GetBytes(++version);
        foreach (var doc in documents.Where(d => d.PetId == pet.Id)) doc.RowVersion = current;
        foreach (var vacc in vaccinations.Where(d => d.PetId == pet.Id)) vacc.RowVersion = current;
        return Task.CompletedTask;
    }
}
