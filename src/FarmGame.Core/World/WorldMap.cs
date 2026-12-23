namespace FarmGame.Core.World;

/// <summary>
/// The world's raster: its size in pixels and how pixels map to ground distance.
/// Per-pixel simulation layers (soil, crop, field work) will hang off this later (02-world-and-map).
/// </summary>
public sealed class WorldMap
{
    public string Name { get; }
    public int WidthPx { get; }
    public int HeightPx { get; }
    public double MetresPerPixel { get; }

    public double WidthMetres => WidthPx * MetresPerPixel;
    public double HeightMetres => HeightPx * MetresPerPixel;
    public double AreaHectares => WidthMetres * HeightMetres / 10_000.0;

    public WorldMap(string name, int widthPx, int heightPx, double metresPerPixel)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthPx);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightPx);
        if (!(metresPerPixel > 0) || double.IsInfinity(metresPerPixel))
            throw new ArgumentOutOfRangeException(nameof(metresPerPixel), metresPerPixel, "Must be a positive number.");

        Name = name;
        WidthPx = widthPx;
        HeightPx = heightPx;
        MetresPerPixel = metresPerPixel;
    }

    public bool Contains(int xPx, int yPx) => xPx >= 0 && yPx >= 0 && xPx < WidthPx && yPx < HeightPx;

    public double ToMetres(double pixels) => pixels * MetresPerPixel;
}
