using StbImageSharp;

namespace FarmGame.Core.World;

/// <summary>
/// A decoded image held in memory as tightly packed 8-bit RGBA, row-major, top row first.
/// Decoding happens on the CPU (no graphics device), so the simulation can read map imagery
/// when running headless.
/// </summary>
public sealed class RasterImage
{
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

    /// <summary>Loads any format stb_image reads (PNG, JPEG, BMP, TGA, …).</summary>
    public static RasterImage LoadFile(string path)
    {
        using var stream = File.OpenRead(path);
        var image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        return new RasterImage(image.Width, image.Height, image.Data);
    }
}
