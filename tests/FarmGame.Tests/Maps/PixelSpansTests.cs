using FarmGame.Core.Maps.Geometry;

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

    private static bool[,] RandomGrid(Random random)
    {
        var grid = new bool[Size, Size];
        var top = random.Next(Size);
        var bottom = random.Next(top, Size + 1);
        for (var y = top; y < bottom; y++)
        for (var x = 0; x < Size; x++)
            grid[x, y] = random.Next(3) == 0;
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
