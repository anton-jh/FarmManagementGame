using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Routing;

/// <summary>
/// Finds the cheapest routes over a <see cref="TravelGraph"/> for the crops standing now (07, Driving). Equal costs are
/// decided by the graph's numbering, so the same question always has the same answer. Keeps its working memory
/// between searches, so one planner must not be used by two threads at once.
/// </summary>
internal sealed class RoutePlanner
{
    /// <summary>What a search looks for, and the box all of it lies in, in map pixels.</summary>
    /// <param name="FromRoadPx">The least way over ground from a road to it, as <see cref="WaysToRoad"/> has it.</param>
    private readonly record struct Goal(Func<int, bool> Is, double Left, double Top, double Right, double Bottom, double FromRoadPx);

    private readonly TravelGraph _graph;
    private readonly DrivingRules _rules;
    private readonly GroundLayer _ground;
    private readonly GroundPath _path;

    private readonly WaysToRoad _toRoad;

    // What the current search knows about each vertex. An entry counts only if its search number is the current one.
    private readonly double[] _cost;
    private readonly int[] _previous;
    private readonly int[] _search;
    private readonly bool[] _done;
    private readonly PriorityQueue<int, (double Cost, int Vertex)> _open = new();
    private int _searches;

    public RoutePlanner(TravelGraph graph, DrivingRules rules, GroundLayer ground)
        : this(graph, rules, ground, new WaysToRoad(graph, rules))
    {
    }

    /// <summary>A planner like another one, for a copy of the ground.</summary>
    public RoutePlanner(RoutePlanner other, GroundLayer ground)
        : this(other._graph, other._rules, ground, other._toRoad)
    {
    }

    private RoutePlanner(TravelGraph graph, DrivingRules rules, GroundLayer ground, WaysToRoad toRoad)
    {
        _toRoad = toRoad;
        _graph = graph;
        _rules = rules;
        _ground = ground;
        _path = new GroundPath(graph);
        _cost = new double[graph.VertexCount];
        _previous = new int[graph.VertexCount];
        _search = new int[graph.VertexCount];
        _done = new bool[graph.VertexCount];
    }

    public TravelGraph Graph => _graph;

    /// <summary>To an exact spot on or right beside a field, in map pixels.</summary>
    public Route ToField(VehiclePose from, Place at, DrivingSpeeds speeds, FieldId field, double x, double y)
    {
        var goal = _graph.NearestGround(field, x, y);
        var cell = _graph.CellAt(goal.X, goal.Y);
        var vertices = Search(at, speeds, GoalAt(_graph.CellVertex(cell)));
        return Build(from, at, vertices, goal, (x, y), speeds);
    }

    /// <summary>To the first farmyard and a parking spot there.</summary>
    public Route ToFarmyard(VehiclePose from, Place at, DrivingSpeeds speeds, double x, double y)
    {
        var yard = _graph.Yard;
        var segment = _graph.Segments[yard.Segment];
        var node = yard.DistancePx == 0 ? segment.From : segment.To;
        return Build(from, at, Search(at, speeds, GoalAt(node)), yard, (x, y), speeds);
    }

    /// <summary>
    /// To where the way into a field leaves the road. If the way there doesn't use a road, to where it reaches the field.
    /// </summary>
    public Route ToEntrance(VehiclePose from, Place at, DrivingSpeeds speeds, FieldId field)
    {
        var index = _graph.FieldIndex(field);
        var ground = _graph.GroundOf(field);
        var vertices = Search(at, speeds, new Goal(v => CellOf(v) is var cell and >= 0 && _graph.Cells[cell].Field == index, ground.Left, ground.Top, ground.Right, ground.Bottom, _toRoad.OfField(index)));
        var last = vertices.FindLastIndex(v => AccessOf(v) >= 0);
        if (last >= 0) return ToAccess(from, at, vertices[..(last + 1)], speeds);
        var cell = _graph.Cells[CellOf(vertices[^1])];
        return Build(from, at, vertices, new GroundPlace(cell.X, cell.Y), null, speeds);
    }

    /// <summary>To the road, by the cheapest way.</summary>
    public Route ToRoad(VehiclePose from, Place at, DrivingSpeeds speeds) =>
        at is RoadPlace ? new Route([], from, at, speeds, _graph.MetresPerPixel) : ToAccess(from, at, Search(at, speeds, new Goal(v => AccessOf(v) >= 0, double.NegativeInfinity, double.NegativeInfinity, double.PositiveInfinity, double.PositiveInfinity, 0)), speeds);

    private Route ToAccess(VehiclePose from, Place at, List<int> vertices, DrivingSpeeds speeds)
    {
        var access = _graph.Accesses[AccessOf(vertices[^1])];
        return Build(from, at, vertices, new RoadPlace(access.Segment, access.DistancePx), null, speeds);
    }

    private int AccessOf(int vertex) => vertex >= _graph.NodeCount && vertex < _graph.CellVertex(0) ? vertex - _graph.NodeCount : -1;

    private int CellOf(int vertex) => vertex >= _graph.CellVertex(0) ? vertex - _graph.CellVertex(0) : -1;

    private Goal GoalAt(int vertex)
    {
        var (x, y) = _graph.Positions[vertex];
        return new Goal(v => v == vertex, x, y, x, y, _toRoad.OfVertex(vertex));
    }

    /// <summary>
    /// The vertices of the cheapest way to the nearest goal, both ends included. Looks first where the cost so far plus
    /// the least it can still cost is lowest.
    /// </summary>
    private List<int> Search(Place from, DrivingSpeeds speeds, Goal goal)
    {
        _searches++;
        _open.Clear();
        var roadCost = 1 / speeds.RoadKmPerHour;
        var fieldCost = _rules.FieldWeight / speeds.FieldKmPerHour;
        var leastCost = Math.Min(roadCost, fieldCost);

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
            else if (AccessOf(vertex) is var a and >= 0)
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
                var cell = CellOf(vertex);
                foreach (var b in _graph.AccessesOf(cell)) Reach(_graph.AccessVertex(b), vertex, _cost[vertex] + _graph.LengthOf(_graph.Accesses[b]) * fieldCost);
                var weight = Weight(cell);
                foreach (var (next, lengthPx) in _graph.Neighbours(cell))
                    if (!IsDone(_graph.CellVertex(next))) Reach(_graph.CellVertex(next), vertex, _cost[vertex] + lengthPx * fieldCost * (weight + Weight(next)) / 2);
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
            if (CellOf(vertex) >= 0) leastLeft = Math.Min(leastLeft, (goal.FromRoadPx > toRoad ? Math.Max(left, goal.FromRoadPx - toRoad) : left) * fieldCost);
            _open.Enqueue(vertex, (cost + leastLeft, vertex));
        }
    }

    private bool IsDone(int vertex) => _search[vertex] == _searches && _done[vertex];

    private double Weight(int cell)
    {
        var (x, y, isHeadland) = (_graph.Cells[cell].X, _graph.Cells[cell].Y, _graph.Cells[cell].IsHeadland);
        return _rules.WeightOf(isHeadland) * (_ground[x, y].IsStandingCrop() ? _rules.StandingCropWeight : 1);
    }

    private List<int> PathTo(int vertex)
    {
        var path = new List<int>();
        for (var v = vertex; v >= 0; v = _previous[v]) path.Add(v);
        path.Reverse();
        return path;
    }

    /// <summary>Turns a way through the graph into straight legs between exact points.</summary>
    private Route Build(VehiclePose from, Place at, List<int> vertices, Place goal, (double X, double Y)? spot, DrivingSpeeds speeds)
    {
        var legs = new List<RouteLeg>();
        double x = from.XPx, y = from.YPx;
        var place = at;

        void DriveTo(RouteSurface surface, Place to)
        {
            var (toX, toY) = PointOf(to);
            legs.Add(new RouteLeg(surface, x, y, toX, toY, to));
            (x, y, place) = (toX, toY, to);
        }

        DriveTo(RouteSurface.Access, at);
        for (var i = 0; i < vertices.Count; i++)
        {
            var vertex = vertices[i];
            if (CellOf(vertex) < 0)
            {
                // A vehicle that is on the ground here reaches the road at the access.
                var previous = i > 0 ? vertices[i - 1] : -1;
                if (place is GroundPlace)
                {
                    var access = _graph.Accesses[AccessOf(vertex)];
                    DriveTo(RouteSurface.Access, new RoadPlace(access.Segment, access.DistancePx));
                }
                else DriveTo(RouteSurface.Road, PlaceOnSegmentTo(vertex, previous, (RoadPlace)place));
                continue;
            }

            // Drive the whole stretch over the ground at once, so it can be straightened.
            var end = i;
            while (end + 1 < vertices.Count && CellOf(vertices[end + 1]) >= 0) end++;
            if (place is not GroundPlace)
            {
                var access = _graph.Accesses[AccessOf(vertices[i - 1])];
                DriveTo(RouteSurface.Access, new GroundPlace(access.X, access.Y));
            }
            GroundPlace to;
            if (end + 1 < vertices.Count)
            {
                var access = _graph.Accesses[AccessOf(vertices[end + 1])];
                to = new GroundPlace(access.X, access.Y);
            }
            else to = (GroundPlace)goal;
            var cells = vertices[i..(end + 1)].ConvertAll(CellOf);
            foreach (var corner in _path.Find((GroundPlace)place, to, cells)) DriveTo(RouteSurface.Field, corner);
            i = end;
        }
        if (spot is { } exact) legs.Add(new RouteLeg(RouteSurface.Access, x, y, exact.X, exact.Y, place));
        return new Route(legs, from, at, speeds, _graph.MetresPerPixel);
    }

    private (double X, double Y) PointOf(Place place) => place switch
    {
        RoadPlace road => _graph.PointOn(road.Segment, road.DistancePx),
        GroundPlace ground => (ground.X + 0.5, ground.Y + 0.5),
        _ => throw new ArgumentException($"Unknown place {place.GetType().Name}.", nameof(place)),
    };

    /// <summary>A road vertex as a place on the segment that leads to it from the vertex before.</summary>
    private RoadPlace PlaceOnSegmentTo(int vertex, int previous, RoadPlace from)
    {
        if (AccessOf(vertex) is var a and >= 0) return new RoadPlace(_graph.Accesses[a].Segment, _graph.Accesses[a].DistancePx);
        if (previous >= 0 && previous < _graph.NodeCount)
        {
            // From node to node: the shortest segment between them, the one the search used.
            var best = -1;
            foreach (var s in _graph.SegmentsAtNode[vertex])
            {
                var (one, other) = (_graph.Segments[s].From, _graph.Segments[s].To);
                if ((one == vertex ? other : one) == previous && _graph.Stops[s].Length == 2 && (best < 0 || _graph.Segments[s].LengthPx < _graph.Segments[best].LengthPx)) best = s;
            }
            from = new RoadPlace(best, 0);
        }
        return new RoadPlace(from.Segment, _graph.Segments[from.Segment].From == vertex ? 0 : _graph.Segments[from.Segment].LengthPx);
    }
}
