using System.Globalization;
using StbImageSharp;

namespace FarmGame.Core.Maps;

/// <summary>
/// A decoded image held in memory as tightly packed 8-bit RGBA, row-major, top row first.
/// Decoded on the CPU, so it works headless.
/// </summary>
public sealed class RasterImage
{
    /// <summary>
    /// Largest image accepted: 2^30 bytes of RGBA (16384 × 16384). stb_image refuses files whose
    /// width × height × channels exceeds 2^30 (measured), so this applies its limit to what we decode to.
    /// </summary>
    public const int MaxPixelCount = (1 << 30) / 4;

    public int Width { get; }
    public int Height { get; }

    /// <summary>Width × Height × 4 bytes: R, G, B, A.</summary>
    public byte[] Rgba { get; }

    public RasterImage(int width, int height, byte[] rgba)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (rgba.LongLength != (long)width * height * 4)
            throw new ArgumentException($"Expected {(long)width * height * 4} bytes for {width}×{height} RGBA, got {rgba.LongLength}.", nameof(rgba));

        Width = width;
        Height = height;
        Rgba = rgba;
    }

    /// <summary>Reads only the image header: its size in pixels.</summary>
    /// <exception cref="InvalidDataException">The image is unreadable or too large; the message is plain words.</exception>
    public static (int Width, int Height) ReadSize(string path)
    {
        using var stream = File.OpenRead(path);
        return ReadSize(stream);
    }

    /// <exception cref="InvalidDataException">The image is unreadable or too large; the message is plain words.</exception>
    public static RasterImage LoadFile(string path)
    {
        using var stream = File.OpenRead(path);
        ReadSize(stream);

        stream.Position = 0;
        ImageResult image;
        try
        {
            image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // StbImageSharp reports decode failures as plain Exception.
            throw new InvalidDataException("Its image data is damaged or unsupported.", ex);
        }
        return new RasterImage(image.Width, image.Height, image.Data);
    }

    private static (int Width, int Height) ReadSize(Stream stream)
    {
        var info = ImageInfo.FromStream(stream)
                   ?? throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture,
                       $"It isn't a supported image, or it has more than {MaxPixelCount:N0} pixels."));
        if ((long)info.Width * info.Height > MaxPixelCount)
            throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture,
                $"It is {info.Width}×{info.Height} px; at most {MaxPixelCount:N0} pixels are supported."));
        return (info.Width, info.Height);
    }
}
