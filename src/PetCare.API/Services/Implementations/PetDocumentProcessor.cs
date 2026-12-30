using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PetCare.API.DTOs.Pets;
using PetCare.API.Exceptions;
using SkiaSharp;

namespace PetCare.API.Services.Implementations;

public sealed partial class PetDocumentProcessor(PetPhotoProcessor photos)
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public const int MaxMultipartBytes = MaxBytes + 64 * 1024;

    public async Task<PetDocumentFile> ProcessAsync(IFormFile file, CancellationToken ct)
    {
        var name = file.FileName.Trim();
        if (name.Length is 0 or > 110 || name.StartsWith('.') || name.IndexOfAny(['/', '\\', ':', '<', '>', '"', '|', '?', '*']) >= 0 ||
            name.Any(ch => char.IsControl(ch) || char.GetUnicodeCategory(ch) == UnicodeCategory.Format))
            throw new AppException("Invalid document name.", "INVALID_PET_DOCUMENT_NAME");

        if (file.Length is <= 0 or > MaxBytes)
            throw new AppException("Invalid document size.", "INVALID_PET_DOCUMENT_SIZE");

        var extension = Path.GetExtension(name).ToLowerInvariant();
        await using var source = file.OpenReadStream();
        var bytes = new byte[checked((int)file.Length)];
        try { await source.ReadExactlyAsync(bytes, ct); }
        catch (EndOfStreamException) { throw Invalid(); }
        if (await source.ReadAsync(new byte[1], ct) != 0) throw Invalid();

        if (extension == ".pdf")
        {
            if (!IsPdf(bytes)) throw Invalid();
            return new PetDocumentFile(bytes, "application/pdf", name);
        }

        using var input = new MemoryStream(bytes, writable: false);
        using var codec = SKCodec.Create(input);
        var valid = extension switch
        {
            ".jpg" or ".jpeg" => codec?.EncodedFormat == SKEncodedImageFormat.Jpeg,
            ".png" => codec?.EncodedFormat == SKEncodedImageFormat.Png,
            ".webp" => codec?.EncodedFormat == SKEncodedImageFormat.Webp,
            _ => false
        };
        if (!valid) throw Invalid();

        try
        {
            var normalized = await photos.ProcessAsync(file, ct);
            return new PetDocumentFile(normalized, "image/webp", Path.ChangeExtension(name, ".webp"));
        }
        catch (AppException) { throw Invalid(); }
    }

    private static bool IsPdf(byte[] bytes)
    {
        if (bytes.Length < 50 || !bytes.AsSpan().StartsWith("%PDF-"u8) ||
            !PdfHeader().IsMatch(Encoding.ASCII.GetString(bytes, 0, 9))) return false;
        var tail = Encoding.ASCII.GetString(bytes.AsSpan(Math.Max(0, bytes.Length - 4096)));
        var match = PdfTrailer().Match(tail);
        if (!match.Success || !int.TryParse(match.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var offset) ||
            offset < 9 || offset >= bytes.Length - 16) return false;

        var xref = bytes.AsSpan(offset, Math.Min(bytes.Length - offset, 4096));
        var prefix = Encoding.ASCII.GetString(xref);
        return prefix.StartsWith("xref", StringComparison.Ordinal)
            ? ClassicXref().IsMatch(prefix) && tail.Contains("/Root", StringComparison.Ordinal)
            : XrefStream().IsMatch(prefix);
    }

    [GeneratedRegex(@"^%PDF-(?:1\.[0-7]|2\.0)[\r\n]")]
    private static partial Regex PdfHeader();
    [GeneratedRegex(@"startxref[\x00\t\r\n ]+([0-9]{1,9})[\t\r\n ]+%%EOF[\x00\t\f\r\n ]*\z")]
    private static partial Regex PdfTrailer();
    [GeneratedRegex(@"^xref\s+\d+\s+\d+\s+\d{10}\s+\d{5}\s+[nf]")]
    private static partial Regex ClassicXref();
    [GeneratedRegex(@"^\d+\s+\d+\s+obj\s*<<[\s\S]*?/Type\s*/XRef\b", RegexOptions.NonBacktracking)]
    private static partial Regex XrefStream();

    private static AppException Invalid() => new("Invalid or unsupported document content.", "INVALID_PET_DOCUMENT");
}
