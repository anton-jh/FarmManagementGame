using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Maps.Geometry;

/// <summary>Pixels touched by lines: boundaries and road centre lines.</summary>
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
