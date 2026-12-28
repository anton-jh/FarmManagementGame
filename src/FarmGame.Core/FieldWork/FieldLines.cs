using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Core.FieldWork;

/// <summary>
/// A field's pixels sorted across the direction it is worked in, so the ground of a strip lies together. Distances
/// along and across are whole numbers of <see cref="UnitsPerMetre"/>, measured at pixel centres, which makes every
/// boundary between strips exact. Never changes, so copies of a simulation share it.
/// </summary>
public sealed class FieldLines
{
    private readonly int[] _cells;
    private readonly WorkDirection _direction;
    private readonly int _mapWidthPx;
    private readonly double _unitsPerPixel;

    /// <param name="mapWidthPx">Turns a pixel into its index in the map.</param>
    public FieldLines(PixelSpans pixels, WorkDirection direction, double metresPerPixel, int mapWidthPx)
    {
        _direction = direction;
        _mapWidthPx = mapWidthPx;
        MetresPerPixel = metresPerPixel;
        var length = Math.Sqrt((double)direction.X * direction.X + direction.Y * direction.Y);
        (DirectionX, DirectionY) = (direction.X / length, direction.Y / length);
        _unitsPerPixel = 2 * length;
        UnitsPerMetre = _unitsPerPixel / metresPerPixel;
        _cells = new int[pixels.PixelCount];
        if (pixels.IsEmpty) return;

        long firstAcross = long.MaxValue, lastAcross = long.MinValue, firstAlong = long.MaxValue, lastAlong = long.MinValue;
        for (var y = pixels.Top; y < pixels.Bottom; y++)
        {
            var row = pixels.Row(y);
            for (var i = 0; i < row.Length; i += 2)
            foreach (var x in (ReadOnlySpan<int>)[row[i], row[i + 1] - 1])
            {
                firstAcross = Math.Min(firstAcross, Across(x, y));
                lastAcross = Math.Max(lastAcross, Across(x, y));
                firstAlong = Math.Min(firstAlong, Along(x, y));
                lastAlong = Math.Max(lastAlong, Along(x, y));
            }
        }
        Whole = new StripArea(firstAcross, lastAcross + 1, firstAlong, lastAlong + 1);

        // Counting sort by distance across; pixels equally far stay in map order.
        var next = new int[lastAcross - firstAcross + 2];
        for (var y = pixels.Top; y < pixels.Bottom; y++)
        {
            var row = pixels.Row(y);
            for (var i = 0; i < row.Length; i += 2)
            for (var x = row[i]; x < row[i + 1]; x++)
                next[Across(x, y) - firstAcross + 1]++;
        }
        for (var i = 1; i < next.Length; i++) next[i] += next[i - 1];
        for (var y = pixels.Top; y < pixels.Bottom; y++)
        {
            var row = pixels.Row(y);
            for (var i = 0; i < row.Length; i += 2)
            for (var x = row[i]; x < row[i + 1]; x++)
                _cells[next[Across(x, y) - firstAcross]++] = y * mapWidthPx + x;
        }
    }

    /// <summary>The unit direction strips run in.</summary>
    public double DirectionX { get; }

    public double DirectionY { get; }

    public double MetresPerPixel { get; }

    public double UnitsPerMetre { get; }

    /// <summary>The smallest area with the whole field in it.</summary>
    public StripArea Whole { get; }

    /// <summary>Every pixel of the field as an index into the map.</summary>
    public ReadOnlySpan<int> Cells => _cells;

    /// <summary>The pixels between two distances across, the second not included.</summary>
    public ReadOnlySpan<int> Between(long acrossFrom, long acrossTo)
    {
        var from = FirstFrom(acrossFrom);
        return _cells.AsSpan(from, FirstFrom(acrossTo) - from);
    }

    public long Along(int cell)
    {
        var (y, x) = Math.DivRem(cell, _mapWidthPx);
        return Along(x, y);
    }

    /// <summary>A position in map pixels.</summary>
    public (double XPx, double YPx) PointAt(double along, double across) =>
        ((along * DirectionX - across * DirectionY) / _unitsPerPixel, (along * DirectionY + across * DirectionX) / _unitsPerPixel);

    /// <summary>The opposite of <see cref="PointAt"/>.</summary>
    public (double Along, double Across) At(double xPx, double yPx) =>
        (2 * xPx * _direction.X + 2 * yPx * _direction.Y, 2 * yPx * _direction.X - 2 * xPx * _direction.Y);

    private long Along(int x, int y) => (2L * x + 1) * _direction.X + (2L * y + 1) * _direction.Y;

    private long Across(int x, int y) => (2L * y + 1) * _direction.X - (2L * x + 1) * _direction.Y;

    /// <summary>The place of the first pixel at least this far across.</summary>
    private int FirstFrom(long across)
    {
        int lo = 0, hi = _cells.Length;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            var (y, x) = Math.DivRem(_cells[mid], _mapWidthPx);
            if (Across(x, y) < across) lo = mid + 1; else hi = mid;
        }
        return lo;
    }
}
