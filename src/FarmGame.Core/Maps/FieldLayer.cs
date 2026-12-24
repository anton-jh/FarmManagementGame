using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Core.Maps;

/// <summary>A map's fields with the pixels each covers. Field-wide figures such as area are counted from these pixels.</summary>
public sealed class FieldLayer
{
    private readonly FieldPixels[] _fields;

    public FieldLayer(IEnumerable<Field> fields, int widthPx, int heightPx)
    {
        _fields = fields.Select(f => new FieldPixels(f, FieldRasteriser.Rasterise(f, widthPx, heightPx))).ToArray();
    }

    /// <summary>In the map file's order.</summary>
    public IReadOnlyList<FieldPixels> Fields => _fields;

    /// <summary>The field covering pixel (x, y), or null. Fields don't overlap on a playable map; if they do, the first in file order wins.</summary>
    public FieldPixels? FieldAt(int x, int y)
    {
        foreach (var field in _fields)
        {
            var pixels = field.Pixels;
            if (y < pixels.Top || y >= pixels.Bottom || x < pixels.Left || x >= pixels.Right) continue;
            if (pixels.Contains(x, y)) return field;
        }
        return null;
    }
}

public sealed record FieldPixels(Field Field, PixelSpans Pixels)
{
    public double AreaHectares(double metresPerPixel) => Pixels.PixelCount * metresPerPixel * metresPerPixel / 10_000.0;
}
