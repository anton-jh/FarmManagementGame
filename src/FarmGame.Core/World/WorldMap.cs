namespace FarmGame.Core.World;

/// <summary>
/// The world's raster: its size in pixels and how pixels map to ground distance.
/// Per-pixel simulation layers (soil, crop, field work) will hang off this later (02-world-and-map).
/// </summary>
public sealed class WorldMap
{
    public string Name { get; }

    /// <summary>Width of the world raster in pixels.</summary>
    public int Width { get; }

    /// <summary>Height of the world raster in pixels.</summary>
    public int Height { get; }

    public double MetresPerPixel { get; }

    public double WidthMetres => Width * MetresPerPixel;
    public double HeightMetres => Height * MetresPerPixel;
    public double AreaHectares => WidthMetres * HeightMetres / 10_000.0;

    public WorldMap(string name, int width, int height, double metresPerPixel)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (!(metresPerPixel > 0))
            throw new ArgumentOutOfRangeException(nameof(metresPerPixel), metresPerPixel, "Must be positive.");

        Name = name;
        Width = width;
        Height = height;
        MetresPerPixel = metresPerPixel;
    }

    public bool Contains(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public double ToMetres(double pixels) => pixels * MetresPerPixel;
}
