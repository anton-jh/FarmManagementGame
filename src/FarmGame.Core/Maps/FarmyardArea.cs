using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Core.Maps;

/// <summary>A farmyard with where it is and the map pixels it covers.</summary>
public sealed class FarmyardArea(Farmyard farmyard, RoadNetwork roads, int mapWidthPx, int mapHeightPx)
{
    private readonly PixelSpans _pixels = FieldRasteriser.Rasterise(farmyard.Outline, mapWidthPx, mapHeightPx);

    public Farmyard Farmyard { get; } = farmyard;

    /// <summary>Its road node, where vehicles come and go.</summary>
    public PixelPoint Position { get; } = roads.Node(farmyard.Node).Position;

    /// <summary>Whether a point in map pixels is in the farmyard. A point on the map's far edges counts as in its last pixels.</summary>
    public bool Contains(double xPx, double yPx) => _pixels.Contains((int)Math.Min(Math.Floor(xPx), mapWidthPx - 1), (int)Math.Min(Math.Floor(yPx), mapHeightPx - 1));
}
