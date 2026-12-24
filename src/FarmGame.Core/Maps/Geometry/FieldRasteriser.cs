using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Maps.Geometry;

/// <summary>
/// Works out which map pixels a field covers. A pixel belongs to a part when its centre is inside the part's outer
/// ring and outside all of its islands; a field is the union of its parts.
/// <para>
/// Integer arithmetic only, so the result is the same on every machine. Ring edges are half-open (they include
/// their top end, not their bottom end), and a pixel centre lying exactly on an edge belongs to the area on the
/// edge's left. So two fields that share an edge share no pixel and leave no gap.
/// </para>
/// </summary>
public static class FieldRasteriser
{
    /// <summary>The field's pixels, clipped to a <paramref name="widthPx"/> × <paramref name="heightPx"/> map.</summary>
    public static PixelSpans Rasterise(Field field, int widthPx, int heightPx)
    {
        var result = PixelSpans.Empty;
        foreach (var part in field.Parts)
        {
            var pixels = Rasterise(part.Outer, widthPx, heightPx);
            foreach (var island in part.Islands) pixels = pixels.Except(Rasterise(island, widthPx, heightPx));
            result = result.Union(pixels);
        }
        return result;
    }

    /// <summary>The pixels whose centres are inside the closed ring (even-odd rule), clipped to the map.</summary>
    public static PixelSpans Rasterise(IReadOnlyList<PixelPoint> ring, int widthPx, int heightPx)
    {
        if (ring.Count < 3) return PixelSpans.Empty;

        var minY = int.MaxValue;
        var maxY = int.MinValue;
        foreach (var p in ring)
        {
            minY = Math.Min(minY, p.Y);
            maxY = Math.Max(maxY, p.Y);
        }
        var top = Math.Max(0, minY);
        var bottom = Math.Min(heightPx, maxY);

        // Edges as (x0, y0, x1, y1) with y0 < y1; horizontal edges never cross a pixel centre row.
        var edges = new List<(long X0, long Y0, long X1, long Y1)>(ring.Count);
        for (var i = 0; i < ring.Count; i++)
        {
            var a = ring[i];
            var b = ring[(i + 1) % ring.Count];
            if (a.Y == b.Y) continue;
            edges.Add(a.Y < b.Y ? (a.X, a.Y, b.X, b.Y) : (b.X, b.Y, a.X, a.Y));
        }
        edges.Sort((e, f) => e.Y0.CompareTo(f.Y0));

        var builder = new PixelSpans.Builder(top);
        var active = new List<(long X0, long Y0, long X1, long Y1)>();
        var thresholds = new List<int>();
        var runs = new List<int>();
        var next = 0;
        for (var y = top; y < bottom; y++)
        {
            // Edge e spans row y when Y0 <= y < Y1, i.e. the row's centre y + 0.5 lies within it.
            while (next < edges.Count && edges[next].Y0 <= y) active.Add(edges[next++]);
            var kept = 0;
            for (var i = 0; i < active.Count; i++)
                if (active[i].Y1 > y) active[kept++] = active[i];
            active.RemoveRange(kept, active.Count - kept);

            thresholds.Clear();
            foreach (var e in active) thresholds.Add(FirstPixelRightOf(e, y));
            thresholds.Sort();

            runs.Clear();
            for (var i = 0; i + 1 < thresholds.Count; i += 2)
            {
                var start = Math.Clamp(thresholds[i], 0, widthPx);
                var end = Math.Clamp(thresholds[i + 1], 0, widthPx);
                if (end > start)
                {
                    runs.Add(start);
                    runs.Add(end);
                }
            }
            builder.AddRow(y, runs);
        }
        return builder.Build();
    }

    /// <summary>
    /// The first pixel column whose centre is strictly right of where the edge crosses row <paramref name="y"/>'s
    /// centre line. The edge crosses at X = N / D with N = 2·x0·dy + (2y + 1 − 2·y0)·dx and D = 2·dy; the column is
    /// floor(X − ½) + 1 = floor((2N − D) / 2D) + 1.
    /// </summary>
    private static int FirstPixelRightOf((long X0, long Y0, long X1, long Y1) e, int y)
    {
        var dx = e.X1 - e.X0;
        var dy = e.Y1 - e.Y0;
        var n = 2 * e.X0 * dy + (2L * y + 1 - 2 * e.Y0) * dx;
        var d = 2 * dy;
        return (int)(FloorDiv(2 * n - d, 2 * d) + 1);
    }

    internal static long FloorDiv(long a, long b)
    {
        var q = a / b;
        return (a % b != 0) && ((a < 0) != (b < 0)) ? q - 1 : q;
    }
}
