namespace FarmGame.Core.Routing;

/// <summary>
/// Finds the exact way over a chain of ground cells: pixel by pixel first, then straightened as far as the cells'
/// pixels allow. The way therefore never leaves the cells, and never crosses an island or a boundary.
/// </summary>
internal sealed class GroundPath(TravelGraph graph)
{
    private const int Size = TravelGraph.LargestCellPx;

    private static readonly (int X, int Y)[] Steps = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    // The cells of the current way: those marked with its number.
    private readonly int[] _way = new int[graph.Cells.Length];
    private int _ways;

    // The search inside one cell, by the pixel's place in the cell's square. A pixel was reached if it has the walk's number.
    private readonly int[] _walk = new int[Size * Size];
    private readonly GroundPlace?[] _previous = new GroundPlace?[Size * Size];
    private readonly Queue<GroundPlace> _queue = new();
    private int _walks;

    /// <summary>The corners after <paramref name="from"/>, the last being <paramref name="to"/>.</summary>
    /// <param name="cells">Cells that touch one after the other; the first holds the start and the last the end.</param>
    public List<GroundPlace> Find(GroundPlace from, GroundPlace to, List<int> cells)
    {
        var pixels = new List<GroundPlace> { from };
        for (var i = 0; i + 1 < cells.Count; i++) CrossInto(cells[i], cells[i + 1], pixels);
        Walk(cells[^1], pixels, p => p == to);

        _ways++;
        foreach (var cell in cells) _way[cell] = _ways;
        var corners = new List<GroundPlace>();
        for (var i = 0; i < pixels.Count - 1;)
        {
            i = FarInSight(pixels, i);
            corners.Add(pixels[i]);
        }
        return corners;
    }

    /// <summary>
    /// A pixel far along the way that can be reached in a straight line. Looks twice as far ahead each time until the
    /// line is blocked, then closes in, so long ways need few checks.
    /// </summary>
    private int FarInSight(List<GroundPlace> pixels, int from)
    {
        var last = pixels.Count - 1;
        // The next pixel is a neighbour and always in sight.
        var seen = from + 1;
        var blocked = last + 1;
        for (var step = 2; seen < last; step *= 2)
        {
            var ahead = Math.Min(from + step, last);
            if (!IsStraightWay(pixels[from], pixels[ahead]))
            {
                blocked = ahead;
                break;
            }
            seen = ahead;
        }
        while (seen + 1 < blocked)
        {
            var middle = (seen + blocked) / 2;
            if (IsStraightWay(pixels[from], pixels[middle])) seen = middle;
            else blocked = middle;
        }
        return seen;
    }

    /// <summary>Goes on to the nearest pixel of the cell that touches the next one, and over the edge.</summary>
    private void CrossInto(int cell, int next, List<GroundPlace> pixels)
    {
        Walk(cell, pixels, p => StepInto(p, next) is not null);
        pixels.Add(StepInto(pixels[^1], next)!);
    }

    private GroundPlace? StepInto(GroundPlace from, int cell)
    {
        foreach (var (dx, dy) in Steps)
            if (Holds(cell, from.X + dx, from.Y + dy)) return new GroundPlace(from.X + dx, from.Y + dy);
        return null;
    }

    /// <summary>Adds the shortest way inside one cell from the last pixel to the nearest one asked for.</summary>
    private void Walk(int cell, List<GroundPlace> pixels, Func<GroundPlace, bool> isEnd)
    {
        var start = pixels[^1];
        _walks++;
        _queue.Clear();
        Reach(start, null);
        while (_queue.TryDequeue(out var at))
        {
            if (isEnd(at))
            {
                var first = pixels.Count;
                for (var p = at; _previous[Index(p)] is { } before; p = before) pixels.Add(p);
                pixels.Reverse(first, pixels.Count - first);
                return;
            }
            foreach (var (dx, dy) in Steps)
            {
                var next = new GroundPlace(at.X + dx, at.Y + dy);
                if (Holds(cell, next.X, next.Y) && _walk[Index(next)] != _walks) Reach(next, at);
            }
        }
        throw new InvalidOperationException($"There is no way on from {start}.");

        void Reach(GroundPlace pixel, GroundPlace? from)
        {
            _walk[Index(pixel)] = _walks;
            _previous[Index(pixel)] = from;
            _queue.Enqueue(pixel);
        }
    }

    private static int Index(GroundPlace pixel) => pixel.Y % Size * Size + pixel.X % Size;

    private bool Holds(int cell, int x, int y) => graph.CellAt(x, y) == cell;

    /// <summary>Whether every pixel the line between two pixels' centres touches is allowed.</summary>
    private bool IsStraightWay(GroundPlace from, GroundPlace to)
    {
        int width = Math.Abs(to.X - from.X), height = Math.Abs(to.Y - from.Y);
        int stepX = Math.Sign(to.X - from.X), stepY = Math.Sign(to.Y - from.Y);
        int x = from.X, y = from.Y;
        for (int ix = 0, iy = 0; ix < width || iy < height;)
        {
            // Whether the line leaves the pixel over its side (negative), its top or bottom, or exactly at the corner.
            var side = (1L + 2 * ix) * height - (1L + 2 * iy) * width;
            if (side == 0 && !(IsAllowed(x + stepX, y) && IsAllowed(x, y + stepY))) return false;
            if (side <= 0)
            {
                x += stepX;
                ix++;
            }
            if (side >= 0)
            {
                y += stepY;
                iy++;
            }
            if (!IsAllowed(x, y)) return false;
        }
        return true;
    }

    private bool IsAllowed(int x, int y) => graph.CellAt(x, y) is var cell and >= 0 && _way[cell] == _ways;
}
