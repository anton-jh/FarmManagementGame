using FarmGame.Core.Collections;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Maps;

public sealed class FieldRasteriserTests
{
    private const int MapSize = 64;

    [Fact]
    public void A_rectangle_covers_exactly_the_pixels_inside_its_corners()
    {
        var pixels = FieldRasteriser.Rasterise(Rect(2, 3, 7, 5), MapSize, MapSize);

        Assert.Equal(10, pixels.PixelCount);
        Assert.True(pixels.Contains(2, 3));
        Assert.True(pixels.Contains(6, 4));
        Assert.False(pixels.Contains(7, 4));
        Assert.False(pixels.Contains(2, 5));
        Assert.False(pixels.Contains(1, 3));
    }

    [Fact]
    public void Ring_direction_does_not_matter()
    {
        var ring = Ring((3, 1), (30, 9), (20, 40), (2, 25));
        var reversed = ring.Reverse().ToValueList();

        AssertSamePixels(FieldRasteriser.Rasterise(ring, MapSize, MapSize), FieldRasteriser.Rasterise(reversed, MapSize, MapSize));
    }

    [Fact]
    public void Pixels_match_a_brute_force_centre_test_on_random_rings()
    {
        var random = new Random(1234);
        for (var iteration = 0; iteration < 300; iteration++)
        {
            // Random rings, self-crossing ones included: the even-odd rule decides.
            var ring = Enumerable.Range(0, random.Next(3, 9)).Select(_ => new PixelPoint(random.Next(-5, MapSize + 5), random.Next(-5, MapSize + 5))).ToValueList();
            var pixels = FieldRasteriser.Rasterise(ring, MapSize, MapSize);

            for (var y = 0; y < MapSize; y++)
            for (var x = 0; x < MapSize; x++)
                Assert.True(CentreInside(ring, x, y) == pixels.Contains(x, y), $"Ring {ring}, pixel ({x}, {y})");
        }
    }

    [Fact]
    public void Fields_sharing_an_edge_share_no_pixel_and_leave_no_gap()
    {
        var random = new Random(99);
        for (var iteration = 0; iteration < 200; iteration++)
        {
            // A fan of triangles around a shared centre: neighbours share an edge, together they make the polygon.
            var centre = new PixelPoint(random.Next(20, 44), random.Next(20, 44));
            var count = random.Next(3, 8);
            var step = 2 * Math.PI / count;
            // One corner per equal slice of the circle, so every fan triangle turns less than half a circle.
            var corners = Enumerable.Range(0, count)
                .Select(i => (Angle: i * step + random.NextDouble() * step * 0.4, Radius: random.Next(5, 20)))
                .Select(c => new PixelPoint(centre.X + (int)Math.Round(Math.Cos(c.Angle) * c.Radius), centre.Y + (int)Math.Round(Math.Sin(c.Angle) * c.Radius)))
                .ToArray();

            var union = PixelSpans.Empty;
            long total = 0;
            for (var i = 0; i < corners.Length; i++)
            {
                var triangle = ValueList.Of(centre, corners[i], corners[(i + 1) % corners.Length]);
                var pixels = FieldRasteriser.Rasterise(triangle, MapSize, MapSize);
                Assert.True(union.Intersect(pixels).IsEmpty, $"Triangles overlap around {centre}");
                union = union.Union(pixels);
                total += pixels.PixelCount;
            }

            var whole = FieldRasteriser.Rasterise(corners.ToValueList(), MapSize, MapSize);
            Assert.Equal(whole.PixelCount, total);
            AssertSamePixels(whole, union);
        }
    }

    [Fact]
    public void Islands_are_cut_out_of_their_part()
    {
        var field = Field(1, "Pond field", Part(Rect(0, 0, 20, 10), Rect(5, 2, 8, 6)));

        var pixels = FieldRasteriser.Rasterise(field, MapSize, MapSize);

        Assert.Equal(200 - 12, pixels.PixelCount);
        Assert.False(pixels.Contains(6, 3));
        Assert.True(pixels.Contains(4, 3));
    }

    [Fact]
    public void A_field_covers_every_one_of_its_parts()
    {
        var field = Field(1, "Split", Part(Rect(0, 0, 4, 4)), Part(Rect(10, 10, 13, 12)));

        var pixels = FieldRasteriser.Rasterise(field, MapSize, MapSize);

        Assert.Equal(16 + 6, pixels.PixelCount);
        Assert.True(pixels.Contains(11, 11));
    }

    [Fact]
    public void Pixels_are_clipped_to_the_map()
    {
        var pixels = FieldRasteriser.Rasterise(Rect(-10, -10, 5, 70), MapSize, MapSize);

        Assert.Equal(5 * MapSize, pixels.PixelCount);
        Assert.Equal(0, pixels.Top);
        Assert.Equal(MapSize, pixels.Bottom);
    }

    [Fact]
    public void Rasterising_is_deterministic_across_threads()
    {
        var ring = Ring((1, 2), (60, 7), (33, 61), (40, 30), (4, 50));
        var expected = Hash(FieldRasteriser.Rasterise(ring, MapSize, MapSize));

        var hashes = new long[64];
        Parallel.For(0, hashes.Length, i => hashes[i] = Hash(FieldRasteriser.Rasterise(ring, MapSize, MapSize)));

        Assert.All(hashes, h => Assert.Equal(expected, h));
    }

    /// <summary>Exact even-odd test of pixel (x, y)'s centre, independent of the rasteriser's run maths.</summary>
    private static bool CentreInside(IReadOnlyList<PixelPoint> ring, int x, int y)
    {
        var inside = false;
        for (var i = 0; i < ring.Count; i++)
        {
            var a = ring[i];
            var b = ring[(i + 1) % ring.Count];
            if (a.Y == b.Y || y < Math.Min(a.Y, b.Y) || y >= Math.Max(a.Y, b.Y)) continue;
            if (a.Y > b.Y) (a, b) = (b, a);
            long dx = b.X - a.X, dy = b.Y - a.Y;
            // The edge crosses the centre line left of the centre: X < x + 0.5, scaled by 2·dy > 0.
            if (2L * a.X * dy + (2L * y + 1 - 2L * a.Y) * dx < (2L * x + 1) * dy) inside = !inside;
        }
        return inside;
    }

    private static void AssertSamePixels(PixelSpans expected, PixelSpans actual)
    {
        Assert.Equal(expected.PixelCount, actual.PixelCount);
        Assert.True(expected.Except(actual).IsEmpty && actual.Except(expected).IsEmpty);
    }

    private static long Hash(PixelSpans pixels)
    {
        long hash = 17;
        for (var y = pixels.Top; y < pixels.Bottom; y++)
            foreach (var x in pixels.Row(y))
                hash = hash * 31 + x * 7 + y;
        return hash;
    }
}
