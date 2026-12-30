using PetCare.API.Entities;
using PetCare.API.Repositories.Interfaces;

namespace PetCare.IntegrationTests.Infrastructure;

internal sealed class TestPetRepository : IPetRepository
{
    public List<Pet> Pets { get; } = [];

    public Task<IReadOnlyList<Pet>> ListOwnedAsync(Guid ownerId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Pet>>(Pets.Where(pet => pet.OwnerUserId == ownerId && pet.DeletedAt == null)
            .OrderBy(pet => pet.Name).ThenBy(pet => pet.Id).ToArray());

    public Task<Pet?> GetOwnedAsync(Guid ownerId, Guid petId, CancellationToken cancellationToken) =>
        Task.FromResult(Pets.SingleOrDefault(pet => pet.OwnerUserId == ownerId && pet.Id == petId && pet.DeletedAt == null));

    public Task AddAsync(Pet pet, CancellationToken cancellationToken)
    {
        Pets.Add(pet);
        return Task.CompletedTask;
    }

    public Task SaveAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
