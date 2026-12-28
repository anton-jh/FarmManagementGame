using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Routing;

/// <summary>
/// Plans the cheapest routes over a <see cref="TravelGraph"/> for the crops standing now (07, Driving). One planner
/// must not be used by two threads at once, because of its <see cref="RouteSearch"/>.
/// </summary>
internal sealed class RoutePlanner
{
    private readonly TravelGraph _graph;
    private readonly RouteSearch _search;
    private readonly GroundPath _path;

    public RoutePlanner(TravelGraph graph, DrivingRules rules, GroundLayer ground)
        : this(graph, new RouteSearch(graph, rules, ground))
    {
    }

    /// <summary>A planner like another one, for a copy of the ground.</summary>
    public RoutePlanner(RoutePlanner other, GroundLayer ground)
        : this(other._graph, new RouteSearch(other._search, ground))
    {
    }

    private RoutePlanner(TravelGraph graph, RouteSearch search)
    {
        _graph = graph;
        _search = search;
        _path = new GroundPath(graph);
    }

    public TravelGraph Graph => _graph;

    /// <summary>To an exact spot on or right beside a field, in map pixels.</summary>
    public Route ToField(VehiclePose from, Place at, DrivingSpeeds speeds, FieldId field, double x, double y)
    {
        var goal = _graph.NearestGround(field, x, y);
        var cell = _graph.CellAt(goal.X, goal.Y);
        var vertices = _search.Find(at, speeds, _search.At(_graph.CellVertex(cell)));
        return Build(from, at, vertices, goal, (x, y), speeds);
    }

    /// <summary>To the first farmyard.</summary>
    public Route ToFarmyard(VehiclePose from, Place at, DrivingSpeeds speeds)
    {
        var yard = _graph.Yard;
        var segment = _graph.Segments[yard.Segment];
        var node = yard.DistancePx == 0 ? segment.From : segment.To;
        return Build(from, at, _search.Find(at, speeds, _search.At(node)), yard, null, speeds);
    }

    /// <summary>
    /// To where the way into a field leaves the road. If the way there doesn't use a road, to where it reaches the field.
    /// </summary>
    public Route ToEntrance(VehiclePose from, Place at, DrivingSpeeds speeds, FieldId field)
    {
        var vertices = _search.Find(at, speeds, _search.On(field));
        var last = vertices.FindLastIndex(v => _graph.AccessOf(v) >= 0);
        if (last >= 0) return ToAccess(from, at, vertices[..(last + 1)], speeds);
        var cell = _graph.Cells[_graph.CellOf(vertices[^1])];
        return Build(from, at, vertices, new GroundPlace(cell.X, cell.Y), null, speeds);
    }

    /// <summary>The way into a field from the first farmyard.</summary>
    public WayIn WayInto(FieldId field, DrivingSpeeds speeds)
    {
        var vertices = _search.Find(_graph.Yard, speeds, _search.On(field));
        var road = vertices.FindLastIndex(v => _graph.AccessOf(v) >= 0);
        // The way ends on the field's first cell. What comes before that is a road or another field.
        var before = _graph.CellOf(vertices[^2]);
        return new WayIn(_graph.AccessOf(vertices[road]), before < 0 ? null : new GroundPlace(_graph.Cells[before].X, _graph.Cells[before].Y));
    }

    /// <summary>To where a way into a field leaves the road.</summary>
    public Route ToRoadOf(WayIn way, VehiclePose from, Place at, DrivingSpeeds speeds) =>
        ToAccess(from, at, _search.Find(at, speeds, _search.At(_graph.AccessVertex(way.Access))), speeds);

    /// <summary>To the road, by the cheapest way.</summary>
    public Route ToRoad(VehiclePose from, Place at, DrivingSpeeds speeds) =>
        at is RoadPlace ? new Route([], from, at, speeds, _graph.MetresPerPixel) : ToAccess(from, at, _search.Find(at, speeds, _search.AnyRoad), speeds);

    private Route ToAccess(VehiclePose from, Place at, List<int> vertices, DrivingSpeeds speeds)
    {
        var access = _graph.Accesses[_graph.AccessOf(vertices[^1])];
        return Build(from, at, vertices, new RoadPlace(access.Segment, access.DistancePx), null, speeds);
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
            if (_graph.CellOf(vertex) < 0)
            {
                // A vehicle that is on the ground here reaches the road at the access.
                var previous = i > 0 ? vertices[i - 1] : -1;
                if (place is GroundPlace)
                {
                    var access = _graph.Accesses[_graph.AccessOf(vertex)];
                    DriveTo(RouteSurface.Access, new RoadPlace(access.Segment, access.DistancePx));
                }
                else DriveTo(RouteSurface.Road, PlaceOnSegmentTo(vertex, previous, (RoadPlace)place));
                continue;
            }

            // Drive the whole stretch over the ground at once, so it can be straightened.
            var end = i;
            while (end + 1 < vertices.Count && _graph.CellOf(vertices[end + 1]) >= 0) end++;
            if (place is not GroundPlace)
            {
                var access = _graph.Accesses[_graph.AccessOf(vertices[i - 1])];
                DriveTo(RouteSurface.Access, new GroundPlace(access.X, access.Y));
            }
            GroundPlace to;
            if (end + 1 < vertices.Count)
            {
                var access = _graph.Accesses[_graph.AccessOf(vertices[end + 1])];
                to = new GroundPlace(access.X, access.Y);
            }
            else to = (GroundPlace)goal;
            var cells = vertices[i..(end + 1)].ConvertAll(_graph.CellOf);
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
        if (_graph.AccessOf(vertex) is var a and >= 0) return new RoadPlace(_graph.Accesses[a].Segment, _graph.Accesses[a].DistancePx);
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
