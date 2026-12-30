using Microsoft.EntityFrameworkCore;
using PetCare.API.Data;
using PetCare.API.Entities;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Interfaces;

namespace PetCare.API.Repositories.Implementations;

public sealed class PetRepository(PetCareDbContext db) : IPetRepository
{
    public async Task<IReadOnlyList<Pet>> ListOwnedAsync(Guid ownerId, CancellationToken cancellationToken) =>
        await db.Pets.AsNoTracking().Where(pet => pet.OwnerUserId == ownerId && pet.DeletedAt == null)
            .OrderBy(pet => pet.Name).ThenBy(pet => pet.Id).ToListAsync(cancellationToken);

    public Task<Pet?> GetOwnedAsync(Guid ownerId, Guid petId, CancellationToken cancellationToken) =>
        db.Pets.SingleOrDefaultAsync(pet => pet.Id == petId && pet.OwnerUserId == ownerId && pet.DeletedAt == null,
            cancellationToken);

    public async Task AddAsync(Pet pet, CancellationToken cancellationToken) =>
        await db.Pets.AddAsync(pet, cancellationToken);

    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new AppException("The pet profile changed. Reload it before retrying.", "PET_CHANGED",
                StatusCodes.Status409Conflict);
        }
    }
}
