using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Maps.Geometry;

/// <summary>Exact integer tests on rings and polylines.</summary>
public static class RingChecks
{
    /// <summary>
    /// The first place where a closed ring touches or crosses itself (other than neighbouring edges meeting at their
    /// shared corner), or null if the ring is simple. Compares every pair of edges: rings drawn by hand are small.
    /// </summary>
    public static PixelPoint? FindSelfIntersection(IReadOnlyList<PixelPoint> ring)
    {
        var n = ring.Count;
        for (var i = 0; i < n; i++)
        {
            var a = ring[i];
            var b = ring[(i + 1) % n];
            for (var j = i + 1; j < n; j++)
            {
                var c = ring[j];
                var d = ring[(j + 1) % n];
                var neighbours = j == i + 1 || (i == 0 && j == n - 1);
                if (neighbours)
                {
                    // Neighbouring edges may only share their common corner; folding back onto each other counts.
                    var shared = j == i + 1 ? b : a;
                    var other1 = j == i + 1 ? a : b;
                    var other2 = j == i + 1 ? d : c;
                    if (Cross(shared, other1, other2) == 0 && Dot(shared, other1, other2) > 0) return shared;
                    continue;
                }
                if (SegmentsTouch(a, b, c, d)) return c;
            }
        }
        return null;
    }

    /// <summary>True when the closed segments ab and cd share at least one point.</summary>
    public static bool SegmentsTouch(PixelPoint a, PixelPoint b, PixelPoint c, PixelPoint d)
    {
        var d1 = Math.Sign(Cross(c, d, a));
        var d2 = Math.Sign(Cross(c, d, b));
        var d3 = Math.Sign(Cross(a, b, c));
        var d4 = Math.Sign(Cross(a, b, d));
        if (d1 * d2 < 0 && d3 * d4 < 0) return true;
        return (d1 == 0 && OnSegment(c, d, a)) || (d2 == 0 && OnSegment(c, d, b)) ||
               (d3 == 0 && OnSegment(a, b, c)) || (d4 == 0 && OnSegment(a, b, d));
    }

    /// <summary>Twice the signed area of triangle o, a, b.</summary>
    private static long Cross(PixelPoint o, PixelPoint a, PixelPoint b) =>
        (long)(a.X - o.X) * (b.Y - o.Y) - (long)(a.Y - o.Y) * (b.X - o.X);

    private static long Dot(PixelPoint o, PixelPoint a, PixelPoint b) =>
        (long)(a.X - o.X) * (b.X - o.X) + (long)(a.Y - o.Y) * (b.Y - o.Y);

    /// <summary>p is on segment ab, given that it is on the line through a and b.</summary>
    private static bool OnSegment(PixelPoint a, PixelPoint b, PixelPoint p) =>
        p.X >= Math.Min(a.X, b.X) && p.X <= Math.Max(a.X, b.X) && p.Y >= Math.Min(a.Y, b.Y) && p.Y <= Math.Max(a.Y, b.Y);
}
