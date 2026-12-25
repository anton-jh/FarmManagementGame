using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Core.Maps;

/// <summary>
/// Finds the field pixels a vehicle can reach from a farmyard (rules in <see cref="MapCheck"/>). Works on pixel runs,
/// not single pixels: the runs of every field, less the boundaries, are joined wherever they touch, then the groups
/// that roads and entrances reach are marked.
/// </summary>
internal sealed class AccessCheck(MapDefinition map, FieldLayer fields, RoadNetwork roads, int widthPx, int heightPx, double metresPerPixel)
{
    // Runs sorted by row then start; row y's runs are _runs[_rowStart[y - _top] .. _rowStart[y - _top + 1]).
    private readonly List<(int Y, int Start, int End, int Field)> _runs = [];
    private int _top;
    private int[] _rowStart = [0];
    private readonly List<int>[] _runsOfField = new List<int>[fields.Fields.Count];
    private int[] _parent = [];

    /// <summary>Adds a problem for each field not fully reached and returns the pixels not reached.</summary>
    public PixelSpans Run(List<MapProblem> problems)
    {
        CollectPassableRuns();
        JoinTouchingRuns();

        var seeded = new bool[_runs.Count];
        foreach (var run in SeedRuns()) seeded[Find(run)] = true;

        for (var f = 0; f < _runsOfField.Length; f++)
        {
            long total = 0, reached = 0;
            PixelPoint? firstUnreached = null;
            foreach (var r in _runsOfField[f])
            {
                var run = _runs[r];
                total += run.End - run.Start;
                if (seeded[Find(r)]) reached += run.End - run.Start;
                else firstUnreached ??= new PixelPoint(run.Start, run.Y);
            }
            if (total == 0) continue;
            var name = fields.Fields[f].Field.Name;
            if (reached == 0) problems.Add(new MapProblem($"Field '{name}' can't be reached from a farmyard.", firstUnreached));
            else if (reached < total) problems.Add(new MapProblem($"Part of field '{name}' can't be reached from a farmyard.", firstUnreached));
        }
        return UnreachedPixels(seeded);
    }

    private PixelSpans UnreachedPixels(bool[] seeded)
    {
        var builder = new PixelSpans.Builder(_top);
        var row = new List<int>();
        for (var y = _top; y < _top + _rowStart.Length - 1; y++)
        {
            row.Clear();
            var (first, end) = RunsInRow(y);
            // Runs come sorted by start; fields that overlap (a problem of its own) give overlapping runs, merged here.
            for (var r = first; r < end; r++)
            {
                if (seeded[Find(r)]) continue;
                var (start, runEnd) = (_runs[r].Start, _runs[r].End);
                if (row.Count > 0 && start <= row[^1]) row[^1] = Math.Max(row[^1], runEnd);
                else
                {
                    row.Add(start);
                    row.Add(runEnd);
                }
            }
            builder.AddRow(y, row);
        }
        return builder.Build();
    }

    /// <summary>Every field's runs less the boundary pixels, sorted by row then start.</summary>
    private void CollectPassableRuns()
    {
        var barrier = PixelSpans.Empty;
        foreach (var boundary in map.Boundaries) barrier = barrier.Union(LineRasteriser.Barrier(boundary.Points, widthPx, heightPx));

        var passable = fields.Fields.Select(f => f.Pixels.Except(barrier)).ToArray();
        for (var f = 0; f < passable.Length; f++) _runsOfField[f] = [];
        if (passable.All(p => p.IsEmpty)) return;

        _top = passable.Where(p => !p.IsEmpty).Min(p => p.Top);
        var bottom = passable.Where(p => !p.IsEmpty).Max(p => p.Bottom);
        _rowStart = new int[bottom - _top + 1];
        var row = new List<(int Y, int Start, int End, int Field)>();
        for (var y = _top; y < bottom; y++)
        {
            row.Clear();
            for (var f = 0; f < passable.Length; f++)
            {
                var runs = passable[f].Row(y);
                for (var i = 0; i < runs.Length; i += 2) row.Add((y, runs[i], runs[i + 1], f));
            }
            row.Sort();
            foreach (var run in row)
            {
                _runsOfField[run.Field].Add(_runs.Count);
                _runs.Add(run);
            }
            _rowStart[y - _top + 1] = _runs.Count;
        }
        _parent = Enumerable.Range(0, _runs.Count).ToArray();
    }

    /// <summary>Runs touching side by side in a row (neighbouring fields), or overlapping between neighbouring rows, are one group.</summary>
    private void JoinTouchingRuns()
    {
        for (var i = 1; i < _runs.Count; i++)
            if (_runs[i].Y == _runs[i - 1].Y && _runs[i].Start <= _runs[i - 1].End) Union(i, i - 1);

        for (var y = _top; y + 1 < _top + _rowStart.Length - 1; y++)
        {
            var (a, aEnd) = RunsInRow(y);
            var (b, bEnd) = RunsInRow(y + 1);
            while (a < aEnd && b < bEnd)
            {
                if (_runs[a].Start < _runs[b].End && _runs[b].Start < _runs[a].End) Union(a, b);
                if (_runs[a].End < _runs[b].End) a++;
                else b++;
            }
        }
    }

    private List<int> SeedRuns()
    {
        var seeds = new List<int>();
        var reachableNodes = NodesConnectedToAFarmyard();

        // Implied access: a road running inside a field.
        foreach (var segment in roads.Segments)
        {
            if (!reachableNodes.Contains(segment.From)) continue;
            var road = LineRasteriser.Capsule(roads.Node(segment.From).Position, roads.Node(segment.To).Position,
                segment.WidthMetres / 2 / metresPerPixel, widthPx, heightPx);
            for (var y = road.Top; y < road.Bottom; y++)
            {
                var (first, end) = RunsInRow(y);
                var roadRuns = road.Row(y);
                for (var r = first; r < end; r++)
                for (var i = 0; i < roadRuns.Length; i += 2)
                    if (_runs[r].Start < roadRuns[i + 1] && roadRuns[i] < _runs[r].End)
                        seeds.Add(r);
            }
        }

        // Explicit entrances reach the field's nearest passable pixel.
        var fieldIndex = fields.Fields.Select((f, i) => (f.Field.Id, i)).ToDictionary(p => p.Id, p => p.i);
        foreach (var entrance in map.Entrances)
        {
            var runs = _runsOfField[fieldIndex[entrance.Field]];
            if (runs.Count == 0) continue;
            switch (entrance)
            {
                case PointEntrance point when reachableNodes.Contains(point.Node):
                    var p = roads.Node(point.Node).Position;
                    seeds.Add(NearestRun(runs, p.X, p.Y));
                    break;
                case SectionEntrance section:
                    var path = ChainPath.Resolve(roads, section)!;
                    if (!reachableNodes.Contains(path.Nodes[0].Id)) break;
                    var toPx = Math.Min(path.LengthPx, section.EndMetres / metresPerPixel);
                    foreach (var (x, y, _) in path.Samples(section.StartMetres / metresPerPixel, toPx))
                        seeds.Add(NearestRun(runs, x, y));
                    break;
            }
        }
        return seeds;
    }

    private HashSet<RoadNodeId> NodesConnectedToAFarmyard()
    {
        var reached = new HashSet<RoadNodeId>();
        var queue = new Queue<RoadNodeId>();
        foreach (var farmyard in map.Farmyards)
            if (reached.Add(farmyard.Node)) queue.Enqueue(farmyard.Node);
        while (queue.TryDequeue(out var node))
        {
            foreach (var segment in roads.SegmentsAtNode(node))
            {
                var other = segment.From == node ? segment.To : segment.From;
                if (reached.Add(other)) queue.Enqueue(other);
            }
        }
        return reached;
    }

    private int NearestRun(List<int> runs, double x, double y)
    {
        var best = runs[0];
        var bestDistance = double.PositiveInfinity;
        foreach (var r in runs)
        {
            var run = _runs[r];
            var dx = Math.Clamp(x, run.Start + 0.5, run.End - 0.5) - x;
            var dy = run.Y + 0.5 - y;
            var distance = dx * dx + dy * dy;
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = r;
        }
        return best;
    }

    /// <summary>Indices of row <paramref name="y"/>'s runs in <see cref="_runs"/>, as [first, end).</summary>
    private (int First, int End) RunsInRow(int y)
    {
        var r = y - _top;
        return r < 0 || r >= _rowStart.Length - 1 ? (0, 0) : (_rowStart[r], _rowStart[r + 1]);
    }

    private int Find(int i)
    {
        while (_parent[i] != i) i = _parent[i] = _parent[_parent[i]];
        return i;
    }

    private void Union(int a, int b)
    {
        a = Find(a);
        b = Find(b);
        // The lower index becomes the root, so the grouping doesn't depend on join order.
        if (a < b) _parent[b] = a;
        else if (b < a) _parent[a] = b;
    }
}
