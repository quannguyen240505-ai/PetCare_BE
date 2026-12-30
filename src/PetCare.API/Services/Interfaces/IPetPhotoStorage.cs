namespace PetCare.API.Services.Interfaces;

public interface IPetPhotoStorage
{
    Task<Guid> SaveAsync(
        byte[] content,
        CancellationToken cancellationToken);

    Task<byte[]?> ReadAsync(
        Guid photoId,
        CancellationToken cancellationToken);

    void Delete(Guid photoId);
}