using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Core.Maps;

/// <summary>A map's fields with the pixels each covers. Field-wide figures such as area are counted from these pixels.</summary>
public sealed class FieldLayer
{
    private readonly FieldPixels[] _fields;

    public FieldLayer(IEnumerable<Field> fields, int widthPx, int heightPx)
        : this(fields.Select(f => new FieldPixels(f, FieldRasteriser.Rasterise(f, widthPx, heightPx))).ToArray(), widthPx, heightPx)
    {
    }

    private FieldLayer(FieldPixels[] fields, int widthPx, int heightPx)
    {
        _fields = fields;
        WidthPx = widthPx;
        HeightPx = heightPx;
    }

    public int WidthPx { get; }

    public int HeightPx { get; }

    /// <summary>
    /// The layer for another set of fields on the same map. Fields that are the same instances as fields here keep
    /// their pixels; only the others are worked out.
    /// </summary>
    public FieldLayer WithFields(IEnumerable<Field> fields)
    {
        var known = new Dictionary<Field, FieldPixels>(ReferenceEqualityComparer.Instance);
        foreach (var field in _fields) known.TryAdd(field.Field, field);
        var result = fields
            .Select(f => known.TryGetValue(f, out var same) ? same : new FieldPixels(f, FieldRasteriser.Rasterise(f, WidthPx, HeightPx)))
            .ToArray();
        return new FieldLayer(result, WidthPx, HeightPx);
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

    /// <summary>The lowest and highest ground among the field's pixels, at their centres.</summary>
    public (float Low, float High) HeightRangeMetres(HeightField heights)
    {
        float low = float.PositiveInfinity, high = float.NegativeInfinity;
        for (var y = Pixels.Top; y < Pixels.Bottom; y++)
        {
            var row = Pixels.Row(y);
            for (var i = 0; i < row.Length; i += 2)
            for (var x = row[i]; x < row[i + 1]; x++)
            {
                var height = heights.HeightAt(x + 0.5, y + 0.5);
                low = Math.Min(low, height);
                high = Math.Max(high, height);
            }
        }
        return (low, high);
    }
}
