using PetCare.API.Entities;

namespace PetCare.API.Repositories.Interfaces;

public interface IPetRepository
{
    Task<IReadOnlyList<Pet>> ListOwnedAsync(Guid ownerId, CancellationToken cancellationToken);
    Task<Pet?> GetOwnedAsync(Guid ownerId, Guid petId, CancellationToken cancellationToken);
    Task AddAsync(Pet pet, CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
}
