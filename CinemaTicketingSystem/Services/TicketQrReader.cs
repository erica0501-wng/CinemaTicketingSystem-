using SkiaSharp;
using ZXing;
using ZXing.Common;

namespace CinemaTicketingSystem.Services;

public static class TicketQrReader
{
    public const int MaxImageBytes = 8 * 1024 * 1024;
    private const long MaxImagePixels = 16_000_000;

    public static string? Read(IFormFile image)
    {
        if (image.Length is <= 0 or > MaxImageBytes) return null;

        using var input = image.OpenReadStream();
        using var codec = SKCodec.Create(input);
        if (codec == null ||
            codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg) ||
            codec.Info.Width <= 0 || codec.Info.Height <= 0 ||
            (long)codec.Info.Width * codec.Info.Height > MaxImagePixels)
            return null;

        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        using var pixels = new SKBitmap(info);
        var buffer = pixels.GetPixels();
        if (buffer == IntPtr.Zero || codec.GetPixels(info, buffer) != SKCodecResult.Success)
            return null;

        var reader = new BarcodeReaderGeneric
        {
            AutoRotate = true,
            Options = new DecodingOptions { PossibleFormats = [BarcodeFormat.QR_CODE], TryHarder = true }
        };
        return reader.Decode(pixels.Bytes, info.Width, info.Height, RGBLuminanceSource.BitmapFormat.RGBA32)?.Text;
    }
}
