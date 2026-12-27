namespace FarmGame.Core.Driving;

/// <summary>
/// Finds the exact way over a chain of ground cells: pixel by pixel first, then straightened as far as the cells'
/// pixels allow. The way therefore never leaves the cells, and never crosses an island or a boundary.
/// </summary>
internal sealed class GroundPath(TravelGraph graph)
{

    private static readonly (int X, int Y)[] Steps = [(1, 0), (-1, 0), (0, 1), (0, -1)];

    private readonly HashSet<int> _allowed = [];

    /// <summary>The corners after <paramref name="from"/>, the last being <paramref name="to"/>.</summary>
    /// <param name="cells">Cells that touch one after the other; the first holds the start and the last the end.</param>
    public List<GroundPlace> Find(GroundPlace from, GroundPlace to, List<int> cells)
    {
        var pixels = new List<GroundPlace> { from };
        for (var i = 0; i + 1 < cells.Count; i++) CrossInto(cells[i], cells[i + 1], pixels);
        Walk(cells[^1], pixels, p => p == to);

        _allowed.Clear();
        _allowed.UnionWith(cells);
        var corners = new List<GroundPlace>();
        var corner = pixels[0];
        for (var i = 1; i < pixels.Count; i++)
        {
            if (IsStraightWay(corner, pixels[i])) continue;
            corner = pixels[i - 1];
            corners.Add(corner);
        }
        if (corner != to) corners.Add(to);
        return corners;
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
        var previous = new Dictionary<GroundPlace, GroundPlace?> { [start] = null };
        var queue = new Queue<GroundPlace>([start]);
        while (queue.TryDequeue(out var at))
        {
            if (isEnd(at))
            {
                var first = pixels.Count;
                for (GroundPlace? p = at; p is not null && p != start; p = previous[p]) pixels.Insert(first, p);
                return;
            }
            foreach (var (dx, dy) in Steps)
            {
                var next = new GroundPlace(at.X + dx, at.Y + dy);
                if (Holds(cell, next.X, next.Y) && previous.TryAdd(next, at)) queue.Enqueue(next);
            }
        }
        throw new InvalidOperationException($"There is no way on from {start}.");
    }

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

    private bool IsAllowed(int x, int y) => graph.CellAt(x, y) is var cell and >= 0 && _allowed.Contains(cell);
}
