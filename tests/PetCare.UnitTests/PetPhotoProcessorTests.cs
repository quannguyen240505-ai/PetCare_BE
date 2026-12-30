using Microsoft.AspNetCore.Http;
using PetCare.API.Exceptions;
using PetCare.API.Services.Implementations;
using SkiaSharp;
using Xunit;

namespace PetCare.UnitTests;

public sealed class PetPhotoProcessorTests
{
    private readonly PetPhotoProcessor _processor = new();

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg)]
    [InlineData(SKEncodedImageFormat.Png)]
    [InlineData(SKEncodedImageFormat.Webp)]
    public async Task ValidImage_IsConvertedToWebp(
        SKEncodedImageFormat format)
    {
        var bytes = CreateImage(format);

        using var stream = new MemoryStream(bytes);

        var file = CreateFile(stream);

        var result = await _processor.ProcessAsync(
            file, CancellationToken.None);

        using var resultStream = new MemoryStream(result);
        using var codec = SKCodec.Create(resultStream);

        Assert.NotNull(codec);
        Assert.Equal(
            SKEncodedImageFormat.Webp,
            codec!.EncodedFormat);

        Assert.Equal(64, codec.Info.Width);
        Assert.Equal(48, codec.Info.Height);
    }

    [Fact]
    public async Task FakeImage_IsRejected()
    {
        using var stream = new MemoryStream(
            System.Text.Encoding.UTF8.GetBytes(
                "This is not a real image"));

        await Assert.ThrowsAsync<AppException>(() =>
            _processor.ProcessAsync(
                CreateFile(stream),
                CancellationToken.None));
    }

    [Fact]
    public async Task EmptyImage_IsRejected()
    {
        using var stream = new MemoryStream();

        await Assert.ThrowsAsync<AppException>(() =>
            _processor.ProcessAsync(
                CreateFile(stream),
                CancellationToken.None));
    }

    [Fact]
    public async Task OversizedFile_IsRejected()
    {
        using var stream = new MemoryStream(
            new byte[PetPhotoProcessor.MaxBytes + 1]);

        await Assert.ThrowsAsync<AppException>(() =>
            _processor.ProcessAsync(
                CreateFile(stream),
                CancellationToken.None));
    }

    [Fact]
    public async Task OversizedDimensions_AreRejected()
    {
        var bytes = CreateImage(
            SKEncodedImageFormat.Png,
            4097,
            16);

        using var stream = new MemoryStream(bytes);

        await Assert.ThrowsAsync<AppException>(() =>
            _processor.ProcessAsync(
                CreateFile(stream),
                CancellationToken.None));
    }

    [Fact]
    public async Task UnsupportedFormat_IsRejected()
    {
        // Valid 1x1 GIF.
        var bytes = Convert.FromBase64String(
            "R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");

        using var stream = new MemoryStream(bytes);

        await Assert.ThrowsAsync<AppException>(() =>
            _processor.ProcessAsync(
                CreateFile(stream),
                CancellationToken.None));
    }

    private static IFormFile CreateFile(Stream stream) =>
        new FormFile(
            stream, 0, stream.Length, "file", "pet.jpg")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/jpeg"
        };

    private static byte[] CreateImage(
        SKEncodedImageFormat format,
        int width = 64,
        int height = 48)
    {
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(SKColors.Orange);

        using var image = SKImage.FromBitmap(bitmap);
        using var encoded = image.Encode(format, 90);

        return encoded.ToArray();
    }
}