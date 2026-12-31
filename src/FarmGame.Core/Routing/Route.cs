using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Routing;

/// <summary>What a stretch of a route runs over.</summary>
public enum RouteSurface
{
    Road,
    Field,

    /// <summary>Between a road and a field, or the last metres to an exact spot.</summary>
    Access,
}

/// <summary>A straight stretch of a route, in map pixels.</summary>
/// <param name="End">Where the vehicle is once the leg is over.</param>
public sealed record RouteLeg(RouteSurface Surface, double FromX, double FromY, double ToX, double ToY, Place End);

/// <summary>All there is to know about a route.</summary>
/// <param name="LegEndsMs">When each leg is over.</param>
internal sealed record RouteState(VehiclePose Start, Place End, ValueList<RouteLeg> Legs, ValueList<long> LegEndsMs);

/// <summary>
/// A drive with known timing at a constant speed on each surface. Times are milliseconds from its start.
/// </summary>
public sealed class Route
{
    private readonly RouteLeg[] _legs;
    private readonly long[] _endMs;
    private readonly VehiclePose _start;

    internal Route(IReadOnlyList<RouteLeg> legs, VehiclePose start, Place startPlace, DrivingSpeeds speeds, double metresPerPixel)
    {
        _legs = legs.Where(l => l.FromX != l.ToX || l.FromY != l.ToY).ToArray();
        _endMs = new long[_legs.Length];
        _start = start with { IsWorking = false };
        // Legs without length aren't driven, but the last one can still say that the road is reached.
        End = legs.Count > 0 ? legs[^1].End : startPlace;
        double ms = 0;
        for (var i = 0; i < _legs.Length; i++)
        {
            double dx = _legs[i].ToX - _legs[i].FromX, dy = _legs[i].ToY - _legs[i].FromY;
            var speed = _legs[i].Surface == RouteSurface.Road ? speeds.RoadKmPerHour : speeds.FieldKmPerHour;
            ms += Math.Sqrt(dx * dx + dy * dy) * metresPerPixel * 3600 / speed;
            _endMs[i] = (long)Math.Ceiling(ms);
        }
    }

    /// <exception cref="InvalidDataException">The state isn't possible on the graph.</exception>
    internal Route(RouteState state, TravelGraph graph)
    {
        (_start, End, _legs, _endMs) = (state.Start, state.End, [.. state.Legs], [.. state.LegEndsMs]);
        if (!_start.IsPossible || !graph.Has(End) || _legs.Length != _endMs.Length) throw new InvalidDataException("A route has no possible start or end.");
        for (var i = 0; i < _legs.Length; i++)
        {
            var leg = _legs[i];
            if (!double.IsFinite(leg.FromX + leg.FromY + leg.ToX + leg.ToY) || leg.FromX == leg.ToX && leg.FromY == leg.ToY || !graph.Has(leg.End) || _endMs[i] < StartOfLegMs(i))
                throw new InvalidDataException("A route has an impossible leg.");
        }
    }

    internal RouteState ToState() => new(_start, End, [.. _legs], [.. _endMs]);

    public IReadOnlyList<RouteLeg> Legs => _legs;

    public long DurationMs => _legs.Length == 0 ? 0 : _endMs[^1];

    internal long StartOfLegMs(int leg) => leg == 0 ? 0 : _endMs[leg - 1];

    internal long EndOfLegMs(int leg) => _endMs[leg];

    /// <summary>Where the vehicle is when it has arrived.</summary>
    public Place End { get; }

    public VehiclePose PoseAt(long ms)
    {
        if (_legs.Length == 0) return _start;
        var i = LegAt(ms);
        var leg = _legs[i];
        double dx = leg.ToX - leg.FromX, dy = leg.ToY - leg.FromY;
        var length = Math.Sqrt(dx * dx + dy * dy);
        var t = ShareOfLeg(i, ms);
        return new VehiclePose(leg.FromX + dx * t, leg.FromY + dy * t, dx / length, dy / length, false);
    }

    /// <summary>What the vehicle drives over at a time, or null if the route has no length.</summary>
    public RouteSurface? SurfaceAt(long ms) => _legs.Length == 0 ? null : _legs[LegAt(ms)].Surface;

    /// <summary>Where a new route can start from if this one is broken off.</summary>
    internal Place PlaceAt(long ms, TravelGraph graph)
    {
        if (_legs.Length == 0) return End;
        var i = LegAt(ms);
        var leg = _legs[i];
        switch (leg)
        {
            case { Surface: RouteSurface.Road, End: RoadPlace end }:
                var pose = PoseAt(ms);
                double dx = leg.ToX - pose.XPx, dy = leg.ToY - pose.YPx;
                var left = Math.Sqrt(dx * dx + dy * dy);
                // The leg runs along its segment in one direction; the end's distance says which.
                var segment = graph.Segments[graph.IndexOf(end.Segment)];
                var towardsEnd = leg.ToX * segment.DirectionX + leg.ToY * segment.DirectionY > leg.FromX * segment.DirectionX + leg.FromY * segment.DirectionY;
                return end with { DistancePx = Math.Clamp(end.DistancePx + (towardsEnd ? -left : left), 0, segment.LengthPx) };
            case { Surface: RouteSurface.Field }:
                var at = PoseAt(ms);
                int x = (int)Math.Floor(at.XPx), y = (int)Math.Floor(at.YPx);
                return graph.CellAt(x, y) >= 0 ? new GroundPlace(x, y) : leg.End;
            default:
                return leg.End;
        }
    }

    /// <summary>Adds the way ahead from a time as points in map pixels, starting where the vehicle is.</summary>
    public void AddPathAhead(long ms, List<VehiclePose> output)
    {
        output.Add(PoseAt(ms));
        if (_legs.Length == 0) return;
        for (var i = LegAt(ms); i < _legs.Length; i++) output.Add(PoseAt(_endMs[i]));
    }

    private double ShareOfLeg(int leg, long ms)
    {
        var startMs = StartOfLegMs(leg);
        return _endMs[leg] == startMs ? 1 : Math.Clamp((double)(ms - startMs) / (_endMs[leg] - startMs), 0, 1);
    }

    /// <summary>The leg under way at a time; one that ends exactly then counts.</summary>
    private int LegAt(long ms)
    {
        var at = Array.BinarySearch(_endMs, ms);
        return Math.Min(at >= 0 ? at : ~at, _legs.Length - 1);
    }
}
