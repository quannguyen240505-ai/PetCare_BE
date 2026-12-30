using PetCare.API.Exceptions;
using SkiaSharp;

namespace PetCare.API.Services.Implementations;

public sealed class PetPhotoProcessor
{
    public const int MaxBytes = 5 * 1024 * 1024;
    public const int MaxDimension = 4096;
    public const int MaxPixels = 12_000_000;

    public async Task<byte[]> ProcessAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file.Length <= 0 || file.Length > MaxBytes)
        {
            throw new AppException(
                "Invalid photo size.",
                "INVALID_PET_PHOTO_SIZE");
        }

        using var input = new MemoryStream();
        await using var source = file.OpenReadStream();

        var buffer = new byte[81920];

        while (true)
        {
            var count = await source.ReadAsync(
                buffer.AsMemory(), cancellationToken);

            if (count == 0)
                break;

            if (input.Length + count > MaxBytes)
            {
                throw new AppException(
                    "Photo exceeds size limit.",
                    "INVALID_PET_PHOTO_SIZE");
            }

            input.Write(buffer, 0, count);
        }

        input.Position = 0;

        using var codec = SKCodec.Create(input);

        if (codec is null ||
            codec.EncodedFormat is not (
                SKEncodedImageFormat.Jpeg or
                SKEncodedImageFormat.Png or
                SKEncodedImageFormat.Webp))
        {
            throw InvalidPhoto();
        }

        var width = codec.Info.Width;
        var height = codec.Info.Height;

        if (width <= 0 || height <= 0 ||
            width > MaxDimension ||
            height > MaxDimension ||
            (long)width * height > MaxPixels ||
            codec.FrameCount > 1)
        {
            throw InvalidPhoto();
        }

        var info = new SKImageInfo(
            width,
            height,
            SKColorType.Rgba8888,
            SKAlphaType.Premul);

        using var bitmap = new SKBitmap(info);

        if (codec.GetPixels(info, bitmap.GetPixels())
            != SKCodecResult.Success)
        {
            throw InvalidPhoto();
        }

        using var oriented = NormalizeOrientation(
            bitmap, codec.EncodedOrigin);
        using var image = SKImage.FromBitmap(oriented);
        using var encoded = image.Encode(
            SKEncodedImageFormat.Webp, 85);

        if (encoded is null ||
            encoded.Size <= 0 ||
            encoded.Size > MaxBytes)
        {
            throw InvalidPhoto();
        }

        return encoded.ToArray();
    }

    private static AppException InvalidPhoto() =>
        new(
            "Invalid or unsupported photo.",
            "INVALID_PET_PHOTO");

    private static SKBitmap NormalizeOrientation(
        SKBitmap source,
        SKEncodedOrigin origin)
    {
        var w = source.Width;
        var h = source.Height;

        var swap = origin is
            SKEncodedOrigin.LeftTop or
            SKEncodedOrigin.RightTop or
            SKEncodedOrigin.RightBottom or
            SKEncodedOrigin.LeftBottom;

        var result = new SKBitmap(
            swap ? h : w,
            swap ? w : h,
            SKColorType.Rgba8888,
            SKAlphaType.Premul);

        using var canvas = new SKCanvas(result);

        canvas.Clear(SKColors.Transparent);

        switch (origin)
        {
            case SKEncodedOrigin.TopRight:
                canvas.Translate(w, 0);
                canvas.Scale(-1, 1);
                break;

            case SKEncodedOrigin.BottomRight:
                canvas.Translate(w, h);
                canvas.RotateDegrees(180);
                break;

            case SKEncodedOrigin.BottomLeft:
                canvas.Translate(0, h);
                canvas.Scale(1, -1);
                break;

            case SKEncodedOrigin.LeftTop:
                canvas.RotateDegrees(90);
                canvas.Scale(1, -1);
                break;

            case SKEncodedOrigin.RightTop:
                canvas.Translate(h, 0);
                canvas.RotateDegrees(90);
                break;

            case SKEncodedOrigin.RightBottom:
                canvas.Translate(h, w);
                canvas.RotateDegrees(90);
                canvas.Scale(-1, 1);
                break;

            case SKEncodedOrigin.LeftBottom:
                canvas.Translate(0, w);
                canvas.RotateDegrees(-90);
                break;
        }

        canvas.DrawBitmap(source, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
        canvas.Flush();

        return result;
    }

}