using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Maps.Geometry;

/// <summary>Pixels covered by lines: boundaries (thin, never leaky) and roads (with a width).</summary>
public static class LineRasteriser
{
    /// <summary>
    /// Every pixel whose square, edges included, touches the polyline. The result is a barrier no 4-connected path
    /// can cross, even where the line runs exactly along pixel edges. Integer arithmetic only.
    /// </summary>
    public static PixelSpans Barrier(IReadOnlyList<PixelPoint> points, int widthPx, int heightPx)
    {
        var rows = new SortedDictionary<int, List<(int Start, int End)>>();
        for (var i = 0; i + 1 < points.Count; i++) AddSegmentBarrier(points[i], points[i + 1], widthPx, heightPx, rows);
        return Build(rows);
    }

    /// <summary>Pixels whose centres are within <paramref name="halfWidthPx"/> of the segment from <paramref name="a"/> to <paramref name="b"/>.</summary>
    public static PixelSpans Capsule(PixelPoint a, PixelPoint b, double halfWidthPx, int widthPx, int heightPx)
    {
        var rows = new SortedDictionary<int, List<(int Start, int End)>>();
        var top = Math.Max(0, (int)Math.Floor(Math.Min(a.Y, b.Y) - halfWidthPx - 1));
        var bottom = Math.Min(heightPx, (int)Math.Ceiling(Math.Max(a.Y, b.Y) + halfWidthPx + 1));
        for (var y = top; y < bottom; y++)
        {
            if (CapsuleRow(a, b, halfWidthPx, y + 0.5) is not var (lo, hi)) continue;
            // Columns whose centre x + 0.5 lies in [lo, hi].
            var start = Math.Max(0, (int)Math.Ceiling(lo - 0.5));
            var end = Math.Min(widthPx, (int)Math.Floor(hi - 0.5) + 1);
            if (end > start) rows[y] = [(start, end)];
        }
        return Build(rows);
    }

    /// <summary>Where the row line Y = <paramref name="cy"/> runs inside the capsule, or null.</summary>
    private static (double Lo, double Hi)? CapsuleRow(PixelPoint a, PixelPoint b, double r, double cy)
    {
        double lo = double.PositiveInfinity, hi = double.NegativeInfinity;

        void Disc(PixelPoint p)
        {
            var dy = cy - p.Y;
            if (dy * dy > r * r) return;
            var half = Math.Sqrt(r * r - dy * dy);
            lo = Math.Min(lo, p.X - half);
            hi = Math.Max(hi, p.X + half);
        }

        Disc(a);
        Disc(b);

        double dx = b.X - a.X, dyS = b.Y - a.Y;
        var lengthSq = dx * dx + dyS * dyS;
        if (lengthSq > 0)
        {
            // The band: projection onto the segment within [0, 1] and perpendicular distance <= r.
            // Both conditions are linear in x along the row, so each gives an interval.
            var length = Math.Sqrt(lengthSq);
            var (pLo, pHi) = Interval(dx / lengthSq, ((cy - a.Y) * dyS - a.X * dx) / lengthSq, 0, 1);
            var (dLo, dHi) = Interval(-dyS / length, (dx * (cy - a.Y) + dyS * a.X) / length, -r, r);
            var bandLo = Math.Max(pLo, dLo);
            var bandHi = Math.Min(pHi, dHi);
            if (bandLo <= bandHi)
            {
                lo = Math.Min(lo, bandLo);
                hi = Math.Max(hi, bandHi);
            }
        }
        return lo <= hi ? (lo, hi) : null;
    }

    /// <summary>The x values where <c>k·x + c</c> lies in [min, max].</summary>
    private static (double Lo, double Hi) Interval(double k, double c, double min, double max)
    {
        if (k == 0) return c >= min && c <= max ? (double.NegativeInfinity, double.PositiveInfinity) : (1, 0);
        var x1 = (min - c) / k;
        var x2 = (max - c) / k;
        return x1 <= x2 ? (x1, x2) : (x2, x1);
    }

    private static void AddSegmentBarrier(PixelPoint a, PixelPoint b, int widthPx, int heightPx, SortedDictionary<int, List<(int, int)>> rows)
    {
        long minY = Math.Min(a.Y, b.Y), maxY = Math.Max(a.Y, b.Y);
        // Rows whose closed band [y, y + 1] meets [minY, maxY].
        for (var y = Math.Max(0, minY - 1); y <= Math.Min(heightPx - 1, maxY); y++)
        {
            var bandTop = Math.Max(y, minY);
            var bandBottom = Math.Min(y + 1, maxY);
            if (bandTop > bandBottom) continue;

            // x range of the segment within the band, as exact fractions over dy (or the whole segment if horizontal).
            long xLoNum, xHiNum, den;
            if (a.Y == b.Y)
            {
                xLoNum = Math.Min(a.X, b.X);
                xHiNum = Math.Max(a.X, b.X);
                den = 1;
            }
            else
            {
                long dx = b.X - a.X, dy = b.Y - a.Y;
                if (dy < 0) (dx, dy) = (-dx, -dy);
                var y0 = a.Y < b.Y ? a.Y : b.Y;
                var x0 = a.Y < b.Y ? a.X : b.X;
                var atTop = x0 * dy + (bandTop - y0) * dx;
                var atBottom = x0 * dy + (bandBottom - y0) * dx;
                xLoNum = Math.Min(atTop, atBottom);
                xHiNum = Math.Max(atTop, atBottom);
                den = dy;
            }

            // Pixel x's closed square [x, x + 1] meets [xLo, xHi] when ceil(xLo) - 1 <= x <= floor(xHi).
            var start = Math.Max(0, -FieldRasteriser.FloorDiv(-xLoNum, den) - 1);
            var end = Math.Min(widthPx, FieldRasteriser.FloorDiv(xHiNum, den) + 1);
            if (end <= start) continue;
            if (!rows.TryGetValue((int)y, out var list)) rows[(int)y] = list = [];
            list.Add(((int)start, (int)end));
        }
    }

    private static PixelSpans Build(SortedDictionary<int, List<(int Start, int End)>> rows)
    {
        if (rows.Count == 0) return PixelSpans.Empty;
        var builder = new PixelSpans.Builder(rows.Keys.First());
        var merged = new List<int>();
        foreach (var (y, runs) in rows)
        {
            runs.Sort();
            merged.Clear();
            foreach (var (start, end) in runs)
            {
                if (merged.Count > 0 && start <= merged[^1]) merged[^1] = Math.Max(merged[^1], end);
                else
                {
                    merged.Add(start);
                    merged.Add(end);
                }
            }
            builder.AddRow(y, merged);
        }
        return builder.Build();
    }
}
