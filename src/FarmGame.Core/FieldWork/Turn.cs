namespace FarmGame.Core.FieldWork;

/// <summary>All there is to know about a turn.</summary>
internal sealed record TurnState(VehiclePose From, VehiclePose To, double ReachPx, long DurationMs);

/// <summary>
/// The way from the end of one strip to the start of the next: a cubic Bézier curve that leaves and arrives straight.
/// Times are milliseconds from its start.
/// </summary>
public sealed class Turn
{
    /// <summary>How many points a turn has in <see cref="AddPathAhead"/>.</summary>
    private const int PathPoints = 12;

    private readonly VehiclePose _from;
    private readonly VehiclePose _to;
    private readonly double _reachPx;

    /// <param name="settings">Its turning time is for a strip right beside the last one. Anything further is driven at <paramref name="drivingKmPerHour"/>.</param>
    public Turn(VehiclePose start, VehiclePose end, PassSettings settings, double drivingKmPerHour, double metresPerPixel)
    {
        _from = start with { IsWorking = false };
        _to = end with { IsWorking = false };
        _reachPx = settings.WidthMetres / metresPerPixel * 1.5;
        double dx = end.XPx - start.XPx, dy = end.YPx - start.YPx;
        var furtherMetres = Math.Max(0, Math.Sqrt(dx * dx + dy * dy) * metresPerPixel - settings.WidthMetres);
        DurationMs = (long)Math.Ceiling(settings.TurnSeconds * 1000 + furtherMetres * 3600 / drivingKmPerHour);
    }

    /// <exception cref="InvalidDataException">The state isn't possible.</exception>
    internal Turn(TurnState state)
    {
        (_from, _to, _reachPx, DurationMs) = (state.From, state.To, state.ReachPx, state.DurationMs);
        if (!_from.IsPossible || !_to.IsPossible || !double.IsFinite(_reachPx) || DurationMs <= 0) throw new InvalidDataException("A turn isn't possible.");
    }

    internal TurnState ToState() => new(_from, _to, _reachPx, DurationMs);

    public long DurationMs { get; }

    public VehiclePose PoseAt(long ms)
    {
        var t = Math.Clamp((double)ms / DurationMs, 0, 1);
        if (t == 0) return _from;
        if (t == 1) return _to;
        double x1 = _from.XPx + _from.DirectionX * _reachPx, y1 = _from.YPx + _from.DirectionY * _reachPx;
        double x2 = _to.XPx - _to.DirectionX * _reachPx, y2 = _to.YPx - _to.DirectionY * _reachPx;
        var u = 1 - t;
        double a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
        double da = u * u, db = 2 * u * t, dc = t * t;
        var dx = da * (x1 - _from.XPx) + db * (x2 - x1) + dc * (_to.XPx - x2);
        var dy = da * (y1 - _from.YPx) + db * (y2 - y1) + dc * (_to.YPx - y2);
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1e-9) (dx, dy, length) = (_from.DirectionX, _from.DirectionY, 1);
        return new VehiclePose(a * _from.XPx + b * x1 + c * x2 + d * _to.XPx, a * _from.YPx + b * y1 + c * y2 + d * _to.YPx, dx / length, dy / length, false);
    }

    /// <summary>Adds the rest of the way after a time as points in map pixels, without where the vehicle is now.</summary>
    public void AddPathAhead(long ms, List<VehiclePose> output)
    {
        for (var step = 1; step <= PathPoints; step++)
            if (DurationMs * step / PathPoints is var at && at > ms) output.Add(PoseAt(at));
    }
}
