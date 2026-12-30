using System.Text;
using Microsoft.AspNetCore.Http;
using PetCare.API.Exceptions;
using PetCare.API.Services.Implementations;
using SkiaSharp;
using Xunit;

namespace PetCare.UnitTests;

public sealed class PetDocumentProcessorTests
{
    private static readonly PetDocumentProcessor Processor = new(new PetPhotoProcessor());
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AcceptsStructurallyValidPdfWithoutTrustingClientMime()
    {
        var bytes = Pdf();
        var output = await Processor.ProcessAsync(File("Giấy tiêm phòng.pdf", bytes), Ct);
        Assert.Equal("application/pdf", output.ContentType);
        Assert.Equal(bytes, output.Bytes);
    }

    [Fact]
    public async Task DecodesAndReencodesImagesAndRejectsMismatchedExtensions()
    {
        using var bitmap = new SKBitmap(2, 2);
        bitmap.Erase(SKColors.Blue);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        var result = await Processor.ProcessAsync(File("certificate.png", png.ToArray()), Ct);
        Assert.Equal("image/webp", result.ContentType);
        Assert.Equal("certificate.webp", result.FileName);
        Assert.Equal("RIFF", Encoding.ASCII.GetString(result.Bytes.AsSpan(0, 4)));
        await Assert.ThrowsAsync<AppException>(() => Processor.ProcessAsync(File("certificate.jpg", png.ToArray()), Ct));
    }

    [Theory]
    [InlineData("../cert.pdf", "INVALID_PET_DOCUMENT_NAME")]
    [InlineData("C:\\cert.pdf", "INVALID_PET_DOCUMENT_NAME")]
    [InlineData("x\r\ncert.pdf", "INVALID_PET_DOCUMENT_NAME")]
    [InlineData("cert.exe", "INVALID_PET_DOCUMENT")]
    public async Task RejectsDangerousNamesOrType(string name, string code)
    {
        var error = await Assert.ThrowsAsync<AppException>(() => Processor.ProcessAsync(File(name, Pdf()), Ct));
        Assert.Equal(code, error.ErrorCode);
    }

    [Fact]
    public async Task RejectsEmptyOversizedAndForgedPdf()
    {
        foreach (var bytes in new[] { Array.Empty<byte>(), new byte[PetDocumentProcessor.MaxBytes + 1],
            Encoding.ASCII.GetBytes("%PDF-1.7\nFake payload only.\nstartxref\n11\n%%EOF"), [.. Pdf(), 77, 90] })
            await Assert.ThrowsAsync<AppException>(() => Processor.ProcessAsync(File("qa.pdf", bytes), Ct));
    }

    private static FormFile File(string name, byte[] bytes) => new(new MemoryStream(bytes), 0, bytes.Length, "file", name)
    {
        Headers = new HeaderDictionary(), ContentType = "application/octet-stream"
    };

    private static byte[] Pdf()
    {
        const string body = "%PDF-1.4\n1 0 obj\n<< /Type /Catalog >>\nendobj\n";
        return Encoding.ASCII.GetBytes(body + $"xref\n0 2\n0000000000 65535 f \n0000000009 00000 n \ntrailer\n<< /Root 1 0 R /Size 2 >>\nstartxref\n{body.Length}\n%%EOF\n");
    }
}
