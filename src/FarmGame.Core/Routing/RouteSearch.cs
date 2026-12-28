using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Routing;

/// <summary>
/// Finds the cheapest way through a <see cref="TravelGraph"/> for the crops standing now. Equal costs are decided by
/// the graph's numbering, so the same question always has the same answer. Keeps its working memory between searches,
/// so it must not be used by two threads at once.
/// </summary>
internal sealed class RouteSearch
{
    /// <summary>What a search looks for, and the box all of it lies in, in map pixels.</summary>
    /// <param name="FromRoadPx">The least way over ground from a road to it, as <see cref="WaysToRoad"/> has it.</param>
    internal readonly record struct Goal(Func<int, bool> Is, double Left, double Top, double Right, double Bottom, double FromRoadPx);

    private readonly TravelGraph _graph;
    private readonly DrivingRules _rules;
    private readonly GroundLayer _ground;
    private readonly WaysToRoad _toRoad;

    // What the current search knows about each vertex. An entry counts only if its search number is the current one.
    private readonly double[] _cost;
    private readonly int[] _previous;
    private readonly int[] _search;
    private readonly bool[] _done;
    private readonly PriorityQueue<int, (double Cost, int Vertex)> _open = new();
    private int _searches;

    public RouteSearch(TravelGraph graph, DrivingRules rules, GroundLayer ground)
        : this(graph, rules, ground, new WaysToRoad(graph, rules))
    {
    }

    /// <summary>A search like another one, for a copy of the ground.</summary>
    public RouteSearch(RouteSearch other, GroundLayer ground)
        : this(other._graph, other._rules, ground, other._toRoad)
    {
    }

    private RouteSearch(TravelGraph graph, DrivingRules rules, GroundLayer ground, WaysToRoad toRoad)
    {
        _graph = graph;
        _rules = rules;
        _ground = ground;
        _toRoad = toRoad;
        _cost = new double[graph.VertexCount];
        _previous = new int[graph.VertexCount];
        _search = new int[graph.VertexCount];
        _done = new bool[graph.VertexCount];
    }

    /// <summary>Wherever a vehicle can get from a field to a road.</summary>
    public Goal AnyRoad => new(v => _graph.AccessOf(v) >= 0, double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity, double.PositiveInfinity, 0);

    public Goal At(int vertex)
    {
        var (x, y) = _graph.Positions[vertex];
        return new Goal(v => v == vertex, x, y, x, y, _toRoad.OfVertex(vertex));
    }

    /// <summary>Any ground of a field.</summary>
    public Goal On(FieldId field)
    {
        var index = _graph.FieldIndex(field);
        var ground = _graph.GroundOf(field);
        return new Goal(v => _graph.CellOf(v) is var cell and >= 0 && _graph.Cells[cell].Field == index, ground.Left, ground.Top, ground.Right, ground.Bottom, _toRoad.OfField(index));
    }

    /// <summary>
    /// The vertices of the cheapest way to the nearest goal, both ends included. Looks first where the cost so far plus
    /// the least it can still cost is lowest.
    /// </summary>
    public List<int> Find(Place from, DrivingSpeeds speeds, Goal goal)
    {
        _searches++;
        _open.Clear();
        var roadCost = 1 / speeds.RoadKmPerHour;
        var fieldCost = _rules.FieldWeight / speeds.FieldKmPerHour;
        var leastCost = Math.Min(roadCost, fieldCost);
        var cropWeight = _rules.StandingCropWeight * speeds.StandingCropWeight;

        switch (from)
        {
            case RoadPlace road:
                var stops = _graph.Stops[road.Segment];
                for (var i = 0; i < stops.Length; i++)
                {
                    // The stops on either side, and any right here.
                    var isNext = i + 1 == stops.Length || stops[i + 1].DistancePx >= road.DistancePx;
                    var isPrevious = i == 0 || stops[i - 1].DistancePx <= road.DistancePx;
                    if (isNext && isPrevious) Reach(stops[i].Vertex, -1, Math.Abs(stops[i].DistancePx - road.DistancePx) * roadCost);
                }
                break;
            case GroundPlace ground:
                Reach(_graph.CellVertex(_graph.CellAt(ground.X, ground.Y)), -1, 0);
                break;
            default:
                throw new ArgumentException($"Unknown place {from.GetType().Name}.", nameof(from));
        }

        while (_open.TryDequeue(out var vertex, out _))
        {
            if (_done[vertex]) continue;
            _done[vertex] = true;
            if (goal.Is(vertex)) return PathTo(vertex);

            if (vertex < _graph.NodeCount)
            {
                foreach (var segment in _graph.SegmentsAtNode[vertex])
                {
                    var stops = _graph.Stops[segment];
                    if (_graph.Segments[segment].From == vertex) Along(segment, 0, 1);
                    if (_graph.Segments[segment].To == vertex) Along(segment, stops.Length - 1, -1);
                }
            }
            else if (_graph.AccessOf(vertex) is var a and >= 0)
            {
                var access = _graph.Accesses[a];
                var stops = _graph.Stops[access.Segment];
                var here = Array.FindIndex(stops, s => s.Vertex == vertex);
                Along(access.Segment, here, 1);
                Along(access.Segment, here, -1);
                Reach(_graph.CellVertex(access.Cell), vertex, _cost[vertex] + _graph.LengthOf(access) * fieldCost);
            }
            else
            {
                var cell = _graph.CellOf(vertex);
                foreach (var b in _graph.AccessesOf(cell)) Reach(_graph.AccessVertex(b), vertex, _cost[vertex] + _graph.LengthOf(_graph.Accesses[b]) * fieldCost);
                var weight = Weight(cell, cropWeight);
                foreach (var (next, lengthPx) in _graph.Neighbours(cell))
                    if (!IsDone(_graph.CellVertex(next))) Reach(_graph.CellVertex(next), vertex, _cost[vertex] + lengthPx * fieldCost * (weight + Weight(next, cropWeight)) / 2);
            }

            void Along(int segment, int stop, int step)
            {
                var stops = _graph.Stops[segment];
                if (stop + step < 0 || stop + step >= stops.Length) return;
                var next = stops[stop + step];
                Reach(next.Vertex, vertex, _cost[vertex] + Math.Abs(next.DistancePx - stops[stop].DistancePx) * roadCost);
            }
        }
        throw new InvalidOperationException($"There is no way from {from}.");

        void Reach(int vertex, int previous, double cost)
        {
            if (_search[vertex] != _searches)
            {
                _search[vertex] = _searches;
                _done[vertex] = false;
            }
            else if (_done[vertex] || cost >= _cost[vertex]) return;
            _cost[vertex] = cost;
            _previous[vertex] = previous;
            var (x, y) = _graph.Positions[vertex];
            double dx = Math.Clamp(x, goal.Left, goal.Right) - x, dy = Math.Clamp(y, goal.Top, goal.Bottom) - y;
            var left = Math.Sqrt(dx * dx + dy * dy);
            var toRoad = _toRoad.OfVertex(vertex);
            // Either the way gets to a road and leaves it again, or from ground, all of it is over ground.
            var leastLeft = left * leastCost + (toRoad + goal.FromRoadPx) * (fieldCost - leastCost);
            if (_graph.CellOf(vertex) >= 0) leastLeft = Math.Min(leastLeft, (goal.FromRoadPx > toRoad ? Math.Max(left, goal.FromRoadPx - toRoad) : left) * fieldCost);
            _open.Enqueue(vertex, (cost + leastLeft, vertex));
        }
    }

    private bool IsDone(int vertex) => _search[vertex] == _searches && _done[vertex];

    private double Weight(int cell, double cropWeight)
    {
        var (x, y, isHeadland) = (_graph.Cells[cell].X, _graph.Cells[cell].Y, _graph.Cells[cell].IsHeadland);
        return _rules.WeightOf(isHeadland) * (_ground[x, y].IsStandingCrop() ? cropWeight : 1);
    }

    private List<int> PathTo(int vertex)
    {
        var path = new List<int>();
        for (var v = vertex; v >= 0; v = _previous[v]) path.Add(v);
        path.Reverse();
        return path;
    }
}
