using PetCare.API.Services.Interfaces;

namespace PetCare.API.Services.Implementations;

public sealed class LocalPetPhotoStorage : IPetPhotoStorage
{
    private readonly string _root;

    public LocalPetPhotoStorage(
        IConfiguration configuration,
        IWebHostEnvironment environment)
    {
        var configured = configuration["PetPhotos:StoragePath"];

        _root = Path.GetFullPath(
            string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(
                    environment.ContentRootPath,
                    "App_Data",
                    "PetPhotos")
                : configured,
            environment.ContentRootPath);
    }

    public async Task<Guid> SaveAsync(
        byte[] content,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_root);

        var id = Guid.NewGuid();
        var destination = GetPath(id);
        var temporary = destination + ".tmp";

        try
        {
            await using (var stream = new FileStream(
                temporary,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81920,
                FileOptions.Asynchronous))
            {
                await stream.WriteAsync(
                    content.AsMemory(),
                    cancellationToken);

                await stream.FlushAsync(cancellationToken);
            }

            cancellationToken.ThrowIfCancellationRequested();

            File.Move(temporary, destination);

            return id;
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    public async Task<byte[]?> ReadAsync(
        Guid photoId,
        CancellationToken cancellationToken)
    {
        try
        {
            return await File.ReadAllBytesAsync(
                GetPath(photoId),
                cancellationToken);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    public void Delete(Guid photoId)
    {
        File.Delete(GetPath(photoId));
    }

    private string GetPath(Guid photoId) =>
        Path.Combine(_root, $"{photoId:N}.webp");
}