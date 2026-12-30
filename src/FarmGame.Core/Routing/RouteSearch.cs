using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Routing;

/// <summary>
/// Finds the cheapest way through a <see cref="TravelGraph"/> for the ground as it is now. Equal costs are decided by
/// the graph's numbering, so the same question always has the same answer. Keeps its working memory between searches,
/// so it must not be used by two threads at once.
/// </summary>
internal sealed class RouteSearch
{
    /// <summary>What a search looks for.</summary>
    /// <param name="Cell">The ground cell it is, or -1 if it is something else or more than one.</param>
    internal readonly record struct Goal(Func<int, bool> Is, Area Area, int Cell = -1);

    /// <summary>A box in map pixels that a goal or all of a field lies in.</summary>
    /// <param name="FromRoadPx">The least way over ground from a road to what is in it, as <see cref="WaysToRoad"/> has it.</param>
    internal readonly record struct Area(double Left, double Top, double Right, double Bottom, double FromRoadPx);

    private readonly TravelGraph _graph;
    private readonly DrivingRules _rules;
    private readonly GroundLayer _ground;

    // Weighted for where on a field a way goes, as its cost is. What is on the ground only makes a way cost more, so this
    // gives the least that is left.
    private readonly WaysToRoad _toRoad;
    private readonly LastStretch _lastStretch;

    // What the current search knows about each vertex. An entry counts only if its search number is the current one.
    private readonly double[] _cost;
    private readonly double[] _leastLeft;
    private readonly int[] _previous;
    private readonly int[] _search;
    private readonly bool[] _done;
    private readonly PriorityQueue<int, (double Cost, int Vertex)> _open = new();
    private int _searches;

    public RouteSearch(TravelGraph graph, DrivingRules rules, GroundLayer ground)
        : this(graph, rules, ground, new WaysToRoad(graph, cell => rules.WeightOf(cell.IsHeadland)))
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
        _lastStretch = new LastStretch(graph);
        _cost = new double[graph.VertexCount];
        _leastLeft = new double[graph.VertexCount];
        _previous = new int[graph.VertexCount];
        _search = new int[graph.VertexCount];
        _done = new bool[graph.VertexCount];
    }

    /// <summary>Wherever a vehicle can get from a field to a road.</summary>
    public Goal AnyRoad => new(v => _graph.AccessOf(v) >= 0, new Area(double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity, double.PositiveInfinity, 0));

    public Goal At(int vertex)
    {
        var (x, y) = _graph.Positions[vertex];
        return new Goal(v => v == vertex, new Area(x, y, x, y, _toRoad.OfVertex(vertex)), _graph.CellOf(vertex));
    }

    /// <summary>Any ground of a field.</summary>
    public Goal On(FieldId field)
    {
        var index = _graph.FieldIndex(field);
        return new Goal(v => _graph.CellOf(v) is var cell and >= 0 && _graph.Cells[cell].Field == index, AreaOf(field));
    }

    /// <summary>Any of some ground cells. There has to be at least one.</summary>
    public Goal OnAny(IReadOnlySet<int> cells)
    {
        var area = new Area(double.PositiveInfinity, double.PositiveInfinity, double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity);
        foreach (var cell in cells)
        {
            var vertex = _graph.CellVertex(cell);
            var (x, y) = _graph.Positions[vertex];
            area = new Area(Math.Min(area.Left, x), Math.Min(area.Top, y), Math.Max(area.Right, x), Math.Max(area.Bottom, y), Math.Min(area.FromRoadPx, _toRoad.OfVertex(vertex)));
        }
        return new Goal(v => cells.Contains(_graph.CellOf(v)), area);
    }

    private Area AreaOf(FieldId field)
    {
        var ground = _graph.GroundOf(field);
        return new Area(ground.Left, ground.Top, ground.Right, ground.Bottom, _toRoad.OfField(_graph.FieldIndex(field)));
    }

    /// <summary>
    /// The vertices of the cheapest way to the nearest goal, both ends included. Looks first where the cost so far plus
    /// the least it can still cost is lowest.
    /// </summary>
    public List<int> Find(Place from, DrivingSpeeds speeds, Goal goal) =>
        Find(from, speeds, goal, -1) ?? throw new InvalidOperationException($"There is no way from {from}.");

    /// <summary>Like <see cref="Find(Place, DrivingSpeeds, Goal)"/>, but never leaves the field that both ends are on. Null if there is no such way.</summary>
    public List<int>? FindWithinField(GroundPlace from, DrivingSpeeds speeds, Goal goal) => Find(from, speeds, goal, _graph.Cells[goal.Cell].Field);

    /// <summary>How much of a way goes through a standing crop, in map pixels.</summary>
    public double CropPx(List<int> vertices)
    {
        var cropPx = 0.0;
        for (var i = 1; i < vertices.Count; i++)
        {
            var (from, to) = (_graph.Positions[vertices[i - 1]], _graph.Positions[vertices[i]]);
            var lengthPx = Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y));
            cropPx += lengthPx * ((IsCrop(vertices[i - 1]) ? 0.5 : 0) + (IsCrop(vertices[i]) ? 0.5 : 0));
        }
        return cropPx;

        bool IsCrop(int vertex) => _graph.CellOf(vertex) is var cell and >= 0 && _ground[_graph.Cells[cell].X, _graph.Cells[cell].Y].IsStandingCrop();
    }

    /// <param name="onlyField">The index of a field to stay on, or -1.</param>
    private List<int>? Find(Place from, DrivingSpeeds speeds, Goal goal, int onlyField)
    {
        _searches++;
        _open.Clear();
        var roadCost = 1 / speeds.RoadKmPerHour;
        var costs = new GroundCosts(_graph, _rules, _ground, speeds);
        var fieldCost = costs.LeastPerPx;
        var leastCost = Math.Min(roadCost, fieldCost);
        var goalField = goal.Cell >= 0 ? _graph.Cells[goal.Cell].Field : -1;
        var fieldArea = goalField >= 0 ? AreaOf(_graph.FieldIdOf(goalField)) : default;
        if (goalField >= 0) _lastStretch.Explore(goal.Cell, costs);

        switch (from)
        {
            case RoadPlace road:
                var stops = _graph.Stops[_graph.IndexOf(road.Segment)];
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
                if (onlyField < 0)
                    foreach (var b in _graph.AccessesOf(cell)) Reach(_graph.AccessVertex(b), vertex, _cost[vertex] + _graph.LengthOf(_graph.Accesses[b]) * fieldCost);
                var weight = costs.WeightOf(cell);
                foreach (var next in _graph.Neighbours(cell))
                    if ((onlyField < 0 || _graph.Cells[next.Cell].Field == onlyField) && !IsDone(_graph.CellVertex(next.Cell))) Reach(_graph.CellVertex(next.Cell), vertex, _cost[vertex] + costs.To(next, weight));
            }

            void Along(int segment, int stop, int step)
            {
                var stops = _graph.Stops[segment];
                if (stop + step < 0 || stop + step >= stops.Length) return;
                var next = stops[stop + step];
                Reach(next.Vertex, vertex, _cost[vertex] + Math.Abs(next.DistancePx - stops[stop].DistancePx) * roadCost);
            }
        }
        return null;

        void Reach(int vertex, int previous, double cost)
        {
            if (_search[vertex] != _searches)
            {
                _search[vertex] = _searches;
                _done[vertex] = false;
                _leastLeft[vertex] = LeastLeft(vertex);
            }
            else if (_done[vertex] || cost >= _cost[vertex]) return;
            _cost[vertex] = cost;
            _previous[vertex] = previous;
            _open.Enqueue(vertex, (cost + _leastLeft[vertex], vertex));
        }

        double LeastLeft(int vertex)
        {
            var left = LeastTo(vertex, goal.Area);
            if (goalField < 0) return left;
            var cell = _graph.CellOf(vertex);
            return Math.Max(left, cell >= 0 && _graph.Cells[cell].Field == goalField ? _lastStretch.From(cell) : LeastTo(vertex, fieldArea) + _lastStretch.FromEdge);
        }

        double LeastTo(int vertex, in Area area)
        {
            var (x, y) = _graph.Positions[vertex];
            double dx = Math.Clamp(x, area.Left, area.Right) - x, dy = Math.Clamp(y, area.Top, area.Bottom) - y;
            var left = Math.Sqrt(dx * dx + dy * dy);
            if (onlyField >= 0) return left * fieldCost;
            var toRoad = _toRoad.OfVertex(vertex);
            // Either the way gets to a road and leaves it again, or from ground, all of it is over ground.
            var least = left * leastCost + (toRoad + area.FromRoadPx) * (fieldCost - leastCost);
            return _graph.CellOf(vertex) < 0 ? least : Math.Min(least, (area.FromRoadPx > toRoad ? Math.Max(left, area.FromRoadPx - toRoad) : left) * fieldCost);
        }
    }

    private bool IsDone(int vertex) => _search[vertex] == _searches && _done[vertex];

    private List<int> PathTo(int vertex)
    {
        var path = new List<int>();
        for (var v = vertex; v >= 0; v = _previous[v]) path.Add(v);
        path.Reverse();
        return path;
    }
}
