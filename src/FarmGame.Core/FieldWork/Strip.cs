using FarmGame.Core.Ground;

namespace FarmGame.Core.FieldWork;

/// <summary>What a strip is made from, apart from the field's pixels.</summary>
/// <param name="IsForward">Whether it runs in the direction the field is worked in, not against it.</param>
internal sealed record StripState(StripArea Area, bool IsForward, double MsPerPiece);

/// <summary>
/// One vehicle's way over one strip of a field, with known timing (03, Field passes). Every pixel of the strip belongs
/// to exactly one piece, and a piece is finished once the vehicle has passed its end. Times are milliseconds from the
/// start of the strip. Uses only operations that give the same result on every machine.
/// </summary>
public sealed class Strip
{
    public const double PieceLengthMetres = 1.0;

    /// <summary>Slower than anything works. An hour for a metre.</summary>
    private const double LongestPieceMs = 3_600_000;

    private readonly FieldLines _lines;
    private readonly int[] _pieceStart;
    private readonly int[] _cells;
    private readonly bool _isForward;
    private readonly long _firstAlong;
    private readonly long _lastAlong;
    private readonly long _unitsPerPiece;
    private readonly double _msPerPiece;

    private Strip(FieldLines lines, StripArea area, (int PixelCount, long FirstAlong, long LastAlong) ground, bool isForward, double msPerPiece)
    {
        _lines = lines;
        Area = area;
        (var pixelCount, _firstAlong, _lastAlong) = ground;
        _isForward = isForward;
        _msPerPiece = msPerPiece;
        _unitsPerPiece = UnitsPerPiece(lines);
        PieceCount = (int)((_lastAlong - _firstAlong) / _unitsPerPiece) + 1;

        var across = AcrossMiddle(area);
        var length = PieceCount * _unitsPerPiece;
        Start = PoseAt(lines.PointAt(_isForward ? _firstAlong : _lastAlong, across));
        End = PoseAt(lines.PointAt(_isForward ? _firstAlong + length : _lastAlong - length, across));

        // Counting sort by piece.
        var between = lines.Between(area.AcrossFrom, area.AcrossTo);
        _pieceStart = new int[PieceCount + 1];
        foreach (var cell in between)
            if (lines.Along(cell) is var along && Contains(along)) _pieceStart[PieceOf(along) + 1]++;
        for (var i = 1; i < _pieceStart.Length; i++) _pieceStart[i] += _pieceStart[i - 1];
        _cells = new int[pixelCount];
        var next = _pieceStart.ToArray();
        foreach (var cell in between)
            if (lines.Along(cell) is var along && Contains(along)) _cells[next[PieceOf(along)]++] = cell;
    }

    /// <summary>The same way at another speed.</summary>
    private Strip(Strip other, double msPerPiece)
    {
        _lines = other._lines;
        _pieceStart = other._pieceStart;
        _cells = other._cells;
        _isForward = other._isForward;
        (_firstAlong, _lastAlong) = (other._firstAlong, other._lastAlong);
        _unitsPerPiece = other._unitsPerPiece;
        _msPerPiece = msPerPiece;
        (Area, PieceCount, Start, End) = (other.Area, other.PieceCount, other.Start, other.End);
    }

    /// <summary>The way over an area from the end nearer to where the vehicle is, or null if no pixel is in it.</summary>
    /// <param name="area">No wider than the vehicle works.</param>
    public static Strip? Over(StripArea area, FieldLines lines, PassSettings settings, VehiclePose from)
    {
        if (GroundIn(area, lines) is not { } ground) return null;
        var across = AcrossMiddle(area);
        var isForward = DistanceSquared(from, lines.PointAt(ground.FirstAlong, across)) <= DistanceSquared(from, lines.PointAt(ground.LastAlong, across));
        return new Strip(lines, area, ground, isForward, MsPerPieceAt(settings.SpeedKmPerHour, lines));
    }

    /// <exception cref="InvalidDataException">The state isn't possible on this field.</exception>
    internal static Strip From(StripState state, FieldLines lines)
    {
        if (state.Area.AcrossFrom < lines.Whole.AcrossFrom || state.Area.AcrossFrom >= state.Area.AcrossTo || state.Area.AcrossTo > lines.Whole.AcrossTo || GroundIn(state.Area, lines) is not { } ground)
            throw new InvalidDataException("A vehicle's strip has no ground.");
        if (!(state.MsPerPiece > 0 && state.MsPerPiece <= LongestPieceMs)) throw new InvalidDataException("A vehicle's strip has no speed.");
        return new Strip(lines, state.Area, ground, state.IsForward, state.MsPerPiece);
    }

    internal StripState ToState() => new(Area, _isForward, _msPerPiece);

    /// <summary>How many pixels an area has and how far along they reach, or null if there are none.</summary>
    private static (int PixelCount, long FirstAlong, long LastAlong)? GroundIn(StripArea area, FieldLines lines)
    {
        var pixelCount = 0;
        long first = long.MaxValue, last = long.MinValue;
        foreach (var cell in lines.Between(area.AcrossFrom, area.AcrossTo))
        {
            var along = lines.Along(cell);
            if (along < area.AlongFrom || along >= area.AlongTo) continue;
            pixelCount++;
            first = Math.Min(first, along);
            last = Math.Max(last, along);
        }
        return pixelCount == 0 ? null : (pixelCount, first, last);
    }

    public StripArea Area { get; }

    public int PieceCount { get; }

    public int PixelCount => _cells.Length;

    public VehiclePose Start { get; }

    public VehiclePose End { get; }

    public long DurationMs => PieceEndMs(PieceCount - 1);

    public double SpeedKmPerHour => _unitsPerPiece / _lines.UnitsPerMetre * 3600 / _msPerPiece;

    /// <summary>The same strip, worked slowly enough to end after a time, but no slower than a speed. At that speed if the time is null.</summary>
    public Strip EndingAfter(long? ms, double slowestKmPerHour) =>
        new(this, Math.Clamp(ms is { } after ? (after + 1.0) / PieceCount : double.PositiveInfinity, _msPerPiece, MsPerPieceAt(slowestKmPerHour, _lines)));

    /// <summary>When the piece is finished.</summary>
    public long PieceEndMs(int piece) => (long)Math.Ceiling((piece + 1) * _msPerPiece);

    /// <summary>How many pieces are finished at a time.</summary>
    public int PiecesDoneAt(long ms)
    {
        var done = (int)Math.Clamp(ms / _msPerPiece, 0, PieceCount);
        // The division can be off by one either way.
        while (done > 0 && PieceEndMs(done - 1) > ms) done--;
        while (done < PieceCount && PieceEndMs(done) <= ms) done++;
        return done;
    }

    /// <summary>The piece a position in map pixels is in, or null if it isn't on the strip.</summary>
    public int? PieceAt(double xPx, double yPx)
    {
        var (along, across) = _lines.At(xPx, yPx);
        if (across < Area.AcrossFrom || across >= Area.AcrossTo) return null;
        var piece = Math.Floor((_isForward ? along - _firstAlong : _lastAlong + 1 - along) / _unitsPerPiece);
        return piece >= 0 && piece < PieceCount ? (int)piece : null;
    }

    /// <summary>The pixels of pieces <paramref name="from"/> up to but not including <paramref name="to"/>, in the order they are worked.</summary>
    public ReadOnlySpan<int> Cells(int from, int to) => _cells.AsSpan(_pieceStart[from], _pieceStart[to] - _pieceStart[from]);

    /// <summary>Adds how many of its pixels have each cover, indexed by cover.</summary>
    public void AddCovers(GroundLayer ground, Span<int> counts)
    {
        foreach (var cell in _cells) counts[(int)ground.Cells[cell]]++;
    }

    /// <summary>What is left of the area once some of its pieces are finished.</summary>
    public StripArea LeftAfter(int pieces)
    {
        if (pieces == 0) return Area;
        return _isForward
            ? Area with { AlongFrom = Math.Min(Area.AlongTo, _firstAlong + pieces * _unitsPerPiece) }
            : Area with { AlongTo = Math.Max(Area.AlongFrom, _lastAlong + 1 - pieces * _unitsPerPiece) };
    }

    /// <summary>Where the vehicle is at a time; before the start and after the end it stands at the strip's ends.</summary>
    public VehiclePose PoseAt(long ms)
    {
        var t = Math.Clamp((double)ms / DurationMs, 0, 1);
        return Start with { XPx = Start.XPx + (End.XPx - Start.XPx) * t, YPx = Start.YPx + (End.YPx - Start.YPx) * t, IsWorking = ms >= 0 && ms < DurationMs };
    }

    private static long UnitsPerPiece(FieldLines lines) => Math.Max(1, (long)(PieceLengthMetres * lines.UnitsPerMetre + 0.5));

    private static double MsPerPieceAt(double kmPerHour, FieldLines lines) => UnitsPerPiece(lines) / lines.UnitsPerMetre * 3600 / kmPerHour;

    private static double AcrossMiddle(StripArea area) => (area.AcrossFrom + area.AcrossTo) / 2.0;

    private bool Contains(long along) => along >= Area.AlongFrom && along < Area.AlongTo;

    private int PieceOf(long along) => (int)((_isForward ? along - _firstAlong : _lastAlong - along) / _unitsPerPiece);

    private VehiclePose PoseAt((double XPx, double YPx) point) =>
        _isForward ? new VehiclePose(point.XPx, point.YPx, _lines.DirectionX, _lines.DirectionY, false) : new VehiclePose(point.XPx, point.YPx, -_lines.DirectionX, -_lines.DirectionY, false);

    private static double DistanceSquared(VehiclePose from, (double XPx, double YPx) to)
    {
        double dx = to.XPx - from.XPx, dy = to.YPx - from.YPx;
        return dx * dx + dy * dy;
    }
}
