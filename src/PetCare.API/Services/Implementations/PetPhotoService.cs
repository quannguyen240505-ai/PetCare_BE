using PetCare.API.DTOs.Pets;
using PetCare.API.Entities;
using PetCare.API.Exceptions;
using PetCare.API.Repositories.Interfaces;
using PetCare.API.Services.Interfaces;

namespace PetCare.API.Services.Implementations;

public sealed class PetPhotoService(
    IPetRepository pets,
    IPetPhotoStorage storage,
    PetPhotoProcessor processor,
    ILogger<PetPhotoService> logger)
{
    public async Task<PetResponse> UploadAsync(
        Guid ownerId,
        Guid petId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        var pet = await RequiredAsync(
            ownerId, petId, cancellationToken);

        var content = await processor.ProcessAsync(
            file, cancellationToken);

        var previousId = pet.PhotoStorageId;

        var newId = await storage.SaveAsync(
            content, cancellationToken);

        pet.PhotoStorageId = newId;
        pet.UpdatedAt = DateTime.UtcNow;

        try
        {
            await pets.SaveAsync(cancellationToken);
        }
        catch (AppException ex) when (
            ex.ErrorCode == "PET_CHANGED")
        {
            TryDelete(newId);
            throw;
        }
        catch
        {
            // The database commit outcome may be uncertain.
            // Preserve files until reconciliation.
            logger.LogWarning(
                "Pet photo update requires reconciliation.");
            throw;
        }

        if (previousId.HasValue)
            TryDelete(previousId.Value);

        return PetResponse.FromEntity(pet);
    }

    public async Task<byte[]> ReadAsync(
        Guid ownerId,
        Guid petId,
        CancellationToken cancellationToken)
    {
        var pet = await RequiredAsync(
            ownerId, petId, cancellationToken);

        if (pet.PhotoStorageId is not Guid photoId)
            throw PhotoNotFound();

        return await storage.ReadAsync(
            photoId, cancellationToken)
            ?? throw PhotoNotFound();
    }

    public async Task<PetResponse> DeleteAsync(
        Guid ownerId,
        Guid petId,
        CancellationToken cancellationToken)
    {
        var pet = await RequiredAsync(
            ownerId, petId, cancellationToken);

        var previousId = pet.PhotoStorageId;

        if (previousId is null && pet.PhotoUrl is null)
            return PetResponse.FromEntity(pet);

        pet.PhotoStorageId = null;
        pet.PhotoUrl = null;
        pet.UpdatedAt = DateTime.UtcNow;

        await pets.SaveAsync(cancellationToken);

        if (previousId.HasValue)
            TryDelete(previousId.Value);

        return PetResponse.FromEntity(pet);
    }

    private async Task<Pet> RequiredAsync(
        Guid ownerId,
        Guid petId,
        CancellationToken cancellationToken) =>
        await pets.GetOwnedAsync(
            ownerId, petId, cancellationToken)
        ?? throw new AppException(
            "Pet not found.",
            "PET_NOT_FOUND",
            StatusCodes.Status404NotFound);

    private static AppException PhotoNotFound() =>
        new(
            "Pet photo not found.",
            "PET_PHOTO_NOT_FOUND",
            StatusCodes.Status404NotFound);

    private void TryDelete(Guid photoId)
    {
        try
        {
            storage.Delete(photoId);
        }
        catch (IOException ex)
        {
            logger.LogWarning(
                ex, "Pet photo cleanup failed.");
        }
        catch (UnauthorizedAccessException ex)
        {
            logger.LogWarning(
                ex, "Pet photo cleanup failed.");
        }
    }
}