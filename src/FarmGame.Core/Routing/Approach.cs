using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Routing;

/// <summary>
/// The last unbroken stretch of road on a way to the farmyard, where a vehicle can stand in line (07, Unloading in turn).
/// Places on it are metres of road left to its end. Never changes, so copies of a simulation share it.
/// </summary>
internal sealed class Approach
{
    /// <summary>Lengths of the same road may differ by this much because of rounding.</summary>
    private const double ToleranceMetres = 1e-6;

    /// <summary>A straight piece of the road.</summary>
    /// <param name="LeftAtStart">How far it is to the end of the approach from where the piece starts.</param>
    private readonly record struct Piece(RouteLeg Leg, double LengthMetres, double LeftAtStart, long StartMs, long EndMs)
    {
        public double LeftAtEnd => LeftAtStart - LengthMetres;

        /// <summary>How much of it is behind a vehicle there.</summary>
        public double ShareAt(double leftMetres) => Math.Clamp((LeftAtStart - leftMetres) / LengthMetres, 0, 1);
    }

    private readonly TravelGraph _graph;
    private readonly VehiclePose _endPose;

    // From the end backwards, as that is what ways to the same place have in common.
    private readonly List<Piece> _pieces = [];
    private readonly List<(RoadSegmentId Segment, double LengthMetres)> _roads = [];

    /// <param name="route">A way to the farmyard.</param>
    public Approach(Route route, TravelGraph graph)
    {
        _graph = graph;
        Route = route;
        _endPose = route.PoseAt(route.DurationMs);
        for (var i = route.Legs.Count - 1; i >= 0 && route.Legs[i] is { Surface: RouteSurface.Road, End: RoadPlace { Segment: var segment } } leg; i--)
        {
            double dx = leg.ToX - leg.FromX, dy = leg.ToY - leg.FromY;
            var length = Math.Sqrt(dx * dx + dy * dy) * graph.MetresPerPixel;
            LengthMetres += length;
            _pieces.Add(new Piece(leg, length, LengthMetres, route.StartOfLegMs(i), route.EndOfLegMs(i)));
            if (_roads.Count > 0 && _roads[^1].Segment == segment) _roads[^1] = (segment, _roads[^1].LengthMetres + length);
            else _roads.Add((segment, length));
        }
    }

    /// <summary>The whole way.</summary>
    public Route Route { get; }

    public double LengthMetres { get; }

    /// <summary>How much road two ways have in common before they reach the farmyard.</summary>
    public double SharedMetres(Approach other)
    {
        var shared = 0.0;
        for (var i = 0; i < Math.Min(_roads.Count, other._roads.Count); i++)
        {
            var (mine, its) = (_roads[i], other._roads[i]);
            if (mine.Segment != its.Segment) break;
            shared += Math.Min(mine.LengthMetres, its.LengthMetres);
            if (Math.Abs(mine.LengthMetres - its.LengthMetres) > ToleranceMetres) break;
        }
        return shared;
    }

    /// <summary>When a vehicle that drives the whole route has this much road left, in milliseconds from the route's start. If that is more than there is, when it gets to the road.</summary>
    public long MsAt(double leftMetres)
    {
        if (_pieces.Count == 0) return Route.DurationMs;
        var piece = PieceAt(leftMetres);
        return piece.StartMs + (long)Math.Ceiling((piece.EndMs - piece.StartMs) * piece.ShareAt(leftMetres));
    }

    /// <summary>How much road is left after this time on the route. All of it before the road is reached.</summary>
    public double LeftAt(long ms)
    {
        foreach (var piece in _pieces)
        {
            if (ms < piece.StartMs) continue;
            if (ms >= piece.EndMs) return piece.LeftAtEnd;
            return piece.LeftAtStart - piece.LengthMetres * (ms - piece.StartMs) / (piece.EndMs - piece.StartMs);
        }
        return LengthMetres;
    }

    public VehiclePose PoseAt(double leftMetres)
    {
        if (_pieces.Count == 0) return _endPose;
        var piece = PieceAt(leftMetres);
        var (leg, share) = (piece.Leg, piece.ShareAt(leftMetres));
        double dx = leg.ToX - leg.FromX, dy = leg.ToY - leg.FromY;
        var length = Math.Sqrt(dx * dx + dy * dy);
        return new VehiclePose(leg.FromX + dx * share, leg.FromY + dy * share, dx / length, dy / length, false);
    }

    /// <summary>Where a new route can start from.</summary>
    public Place PlaceAt(double leftMetres)
    {
        if (_pieces.Count == 0 || leftMetres <= 0) return Route.End;
        var pose = PoseAt(leftMetres);
        var segment = ((RoadPlace)PieceAt(leftMetres).Leg.End).Segment;
        var road = _graph.Segments[_graph.IndexOf(segment)];
        var distancePx = (pose.XPx - road.FromX) * road.DirectionX + (pose.YPx - road.FromY) * road.DirectionY;
        return new RoadPlace(segment, Math.Clamp(distancePx, 0, road.LengthPx));
    }

    private Piece PieceAt(double leftMetres)
    {
        foreach (var piece in _pieces)
            if (leftMetres <= piece.LeftAtStart) return piece;
        return _pieces[^1];
    }
}
