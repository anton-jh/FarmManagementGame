using FarmGame.Core.Maps.Geometry;
using FarmGame.Desktop.Map.Overlays;

namespace FarmGame.Tests.Maps;

public sealed class PixelSpansTests
{
    private const int Size = 24;

    [Fact]
    public void Builder_merges_touching_runs_and_drops_empty_rows_at_the_ends()
    {
        var builder = new PixelSpans.Builder(0);
        builder.AddRow(0, []);
        builder.AddRow(2, [1, 3, 3, 5, 7, 7]);
        builder.AddRow(3, []);
        var spans = builder.Build();

        Assert.Equal(2, spans.Top);
        Assert.Equal(1, spans.RowCount);
        Assert.Equal([1, 5], spans.Row(2).ToArray());
        Assert.Equal(4, spans.PixelCount);
        Assert.Equal((1, 5), (spans.Left, spans.Right));
    }

    [Fact]
    public void Set_operations_match_brute_force()
    {
        var random = new Random(7);
        for (var iteration = 0; iteration < 200; iteration++)
        {
            var a = RandomGrid(random);
            var b = RandomGrid(random);
            var sa = ToSpans(a);
            var sb = ToSpans(b);

            AssertMatches(sa.Union(sb), (x, y) => a[x, y] || b[x, y]);
            AssertMatches(sa.Intersect(sb), (x, y) => a[x, y] && b[x, y]);
            AssertMatches(sa.Except(sb), (x, y) => a[x, y] && !b[x, y]);
        }
    }

    [Fact]
    public void Fill_rectangles_cover_the_pixels_exactly_once()
    {
        var random = new Random(3);
        for (var iteration = 0; iteration < 200; iteration++)
        {
            var grid = RandomGrid(random, blocky: true);
            var spans = ToSpans(grid);
            var covered = new int[Size, Size];
            foreach (var r in FieldFillMesh.Rectangles(spans))
                for (var y = r.Top; y < r.Bottom; y++)
                for (var x = r.Left; x < r.Right; x++)
                    covered[x, y]++;

            for (var y = 0; y < Size; y++)
            for (var x = 0; x < Size; x++)
                Assert.Equal(grid[x, y] ? 1 : 0, covered[x, y]);
        }
    }

    [Fact]
    public void Repeated_rows_merge_into_one_rectangle()
    {
        var builder = new PixelSpans.Builder(5);
        for (var y = 5; y < 15; y++) builder.AddRow(y, [2, 9]);

        var rectangle = Assert.Single(FieldFillMesh.Rectangles(builder.Build()));

        Assert.Equal(new Microsoft.Xna.Framework.Rectangle(2, 5, 7, 10), rectangle);
    }

    private static bool[,] RandomGrid(Random random, bool blocky = false)
    {
        var grid = new bool[Size, Size];
        var top = random.Next(Size);
        var bottom = random.Next(top, Size + 1);
        for (var y = top; y < bottom; y++)
        for (var x = 0; x < Size; x++)
            grid[x, y] = blocky && y > top ? grid[x, y - 1] ^ (random.Next(8) == 0) : random.Next(3) == 0;
        return grid;
    }

    private static PixelSpans ToSpans(bool[,] grid)
    {
        var builder = new PixelSpans.Builder(0);
        var runs = new List<int>();
        for (var y = 0; y < Size; y++)
        {
            runs.Clear();
            for (var x = 0; x < Size; x++)
            {
                if (!grid[x, y] || (x > 0 && grid[x - 1, y])) continue;
                var end = x;
                while (end < Size && grid[end, y]) end++;
                runs.Add(x);
                runs.Add(end);
            }
            builder.AddRow(y, runs);
        }
        return builder.Build();
    }

    private static void AssertMatches(PixelSpans spans, Func<int, int, bool> expected)
    {
        long count = 0;
        for (var y = 0; y < Size; y++)
        for (var x = 0; x < Size; x++)
        {
            Assert.Equal(expected(x, y), spans.Contains(x, y));
            if (expected(x, y)) count++;
        }
        Assert.Equal(count, spans.PixelCount);
    }
}
