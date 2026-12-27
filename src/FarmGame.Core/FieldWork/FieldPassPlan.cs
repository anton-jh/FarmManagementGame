using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Core.FieldWork;

/// <summary>Where a vehicle is during a pass: a map position in pixels and the unit direction it faces.</summary>
public readonly record struct VehiclePose(double XPx, double YPx, double DirectionX, double DirectionY, bool IsWorking);

/// <summary>
/// One pass over a field: parallel swaths worked back and forth, with known timing (03, Field passes). Every pixel
/// belongs to exactly one piece of one swath, and a piece is finished once the vehicle has passed its end.
/// Times are milliseconds from the start of the pass. Uses only operations that give the same result on every machine.
/// </summary>
public sealed class FieldPassPlan
{
    public const double PieceLengthMetres = 1.0;

    /// <summary>How many points a turn has in <see cref="AddPathAhead"/>.</summary>
    private const int TurnPoints = 12;

    private readonly record struct Swath(long StartMs, long WorkMs, int FirstPiece, int PieceCount, double FromX, double FromY, double ToX, double ToY);

    private readonly Swath[] _swaths;
    private readonly long[] _pieceEndMs;
    private readonly int[] _pieceStart;
    private readonly int[] _cells;
    private readonly double _directionX;
    private readonly double _directionY;
    private readonly double _turnReachPx;
    private readonly double _turnMs;

    /// <param name="mapWidthPx">Turns a pixel into the index the plan hands out.</param>
    public FieldPassPlan(PixelSpans pixels, WorkDirection direction, Implement implement, double metresPerPixel, int mapWidthPx)
    {
        if (pixels.IsEmpty) throw new ArgumentException("A field without pixels can't be worked.", nameof(pixels));

        var length = Math.Sqrt((double)direction.X * direction.X + direction.Y * direction.Y);
        _directionX = direction.X / length;
        _directionY = direction.Y / length;
        _turnMs = implement.TurnSeconds * 1000;
        _turnReachPx = implement.WorkingWidthMetres / metresPerPixel * 1.5;

        // Distances are kept as whole numbers of 1 / (2 × length) pixels, measured at pixel centres.
        long Along(int x, int y) => (2L * x + 1) * direction.X + (2L * y + 1) * direction.Y;
        long Across(int x, int y) => (2L * y + 1) * direction.X - (2L * x + 1) * direction.Y;
        var unitsPerPixel = 2 * length;
        var unitsPerSwath = implement.WorkingWidthMetres / metresPerPixel * unitsPerPixel;
        var unitsPerPiece = PieceLengthMetres / metresPerPixel * unitsPerPixel;
        var msPerMetre = 3600.0 / implement.SpeedKmPerHour;

        long firstAcross = long.MaxValue, lastAcross = long.MinValue;
        ForEach(pixels, (x, y) =>
        {
            firstAcross = Math.Min(firstAcross, Across(x, y));
            lastAcross = Math.Max(lastAcross, Across(x, y));
        });
        int SwathOf(int x, int y) => (int)((Across(x, y) - firstAcross) / unitsPerSwath);

        var swathCount = (int)((lastAcross - firstAcross) / unitsPerSwath) + 1;
        var min = new long[swathCount];
        var max = new long[swathCount];
        Array.Fill(min, long.MaxValue);
        Array.Fill(max, long.MinValue);
        ForEach(pixels, (x, y) =>
        {
            var swath = SwathOf(x, y);
            min[swath] = Math.Min(min[swath], Along(x, y));
            max[swath] = Math.Max(max[swath], Along(x, y));
        });

        // A strip narrower than the implement can miss every pixel centre; there is nothing to work there.
        var swathIndex = new int[swathCount];
        var swaths = new List<Swath>(swathCount);
        var pieceEndMs = new List<long>();
        long startMs = 0;
        for (var i = 0; i < swathCount; i++)
        {
            swathIndex[i] = swaths.Count;
            if (min[i] > max[i]) continue;

            var forward = swaths.Count % 2 == 0;
            var pieces = (int)((max[i] - min[i]) / unitsPerPiece) + 1;
            for (var piece = 0; piece < pieces; piece++)
                pieceEndMs.Add(startMs + (long)Math.Ceiling((piece + 1) * PieceLengthMetres * msPerMetre));
            var workMs = pieceEndMs[^1] - startMs;

            var across = (firstAcross + (i + 0.5) * unitsPerSwath) / unitsPerPixel;
            var from = (forward ? min[i] : max[i]) / unitsPerPixel;
            var to = from + (forward ? pieces : -pieces) * unitsPerPiece / unitsPerPixel;
            swaths.Add(new Swath(startMs, workMs, pieceEndMs.Count - pieces, pieces,
                from * _directionX - across * _directionY, from * _directionY + across * _directionX,
                to * _directionX - across * _directionY, to * _directionY + across * _directionX));
            startMs += workMs + (long)Math.Ceiling(_turnMs);
        }
        _swaths = [.. swaths];
        _pieceEndMs = [.. pieceEndMs];
        DurationMs = _pieceEndMs[^1];

        // Counting sort of the pixels by piece; within a piece they stay in map order.
        int PieceOf(int x, int y)
        {
            var i = SwathOf(x, y);
            var swath = swathIndex[i];
            var distance = swath % 2 == 0 ? Along(x, y) - min[i] : max[i] - Along(x, y);
            return _swaths[swath].FirstPiece + (int)(distance / unitsPerPiece);
        }
        _pieceStart = new int[_pieceEndMs.Length + 1];
        ForEach(pixels, (x, y) => _pieceStart[PieceOf(x, y) + 1]++);
        for (var i = 1; i < _pieceStart.Length; i++) _pieceStart[i] += _pieceStart[i - 1];
        _cells = new int[pixels.PixelCount];
        var next = _pieceStart.ToArray();
        ForEach(pixels, (x, y) => _cells[next[PieceOf(x, y)]++] = y * mapWidthPx + x);
    }

    public long DurationMs { get; }

    public int PieceCount => _pieceEndMs.Length;

    /// <summary>When the piece is finished.</summary>
    public long PieceEndMs(int piece) => _pieceEndMs[piece];

    /// <summary>When the swath the piece belongs to is finished.</summary>
    public long SwathEndMs(int piece)
    {
        var swath = _swaths.Length - 1;
        while (_swaths[swath].FirstPiece > piece) swath--;
        return _swaths[swath].StartMs + _swaths[swath].WorkMs;
    }

    /// <summary>How many pieces are finished at a time.</summary>
    public int PiecesDoneAt(long ms)
    {
        var at = Array.BinarySearch(_pieceEndMs, ms);
        return at >= 0 ? at + 1 : ~at;
    }

    /// <summary>The pixels of pieces <paramref name="from"/> up to but not including <paramref name="to"/>, in the order they are worked.</summary>
    public ReadOnlySpan<int> Cells(int from, int to) => _cells.AsSpan(_pieceStart[from], _pieceStart[to] - _pieceStart[from]);

    /// <summary>Every pixel of the field, in the order they are worked.</summary>
    public ReadOnlySpan<int> AllCells => _cells;

    /// <summary>Where the vehicle is at a time; before the start and after the end it stands at the path's ends.</summary>
    public VehiclePose PoseAt(long ms)
    {
        ms = Math.Clamp(ms, 0, DurationMs);
        var index = SwathAt(ms);
        var swath = _swaths[index];
        var side = index % 2 == 0 ? 1.0 : -1.0;
        var elapsed = ms - swath.StartMs;
        if (elapsed <= swath.WorkMs)
        {
            var t = (double)elapsed / swath.WorkMs;
            return new VehiclePose(swath.FromX + (swath.ToX - swath.FromX) * t, swath.FromY + (swath.ToY - swath.FromY) * t,
                _directionX * side, _directionY * side, ms < DurationMs);
        }
        return TurnPose(swath, _swaths[index + 1], side, Math.Min(1, (elapsed - swath.WorkMs) / _turnMs));
    }

    /// <summary>
    /// Adds the path from where the vehicle is at a time to the end of its swath, then over the next
    /// <paramref name="moreSwaths"/> swaths with the turns before them, as points in map pixels.
    /// </summary>
    public void AddPathAhead(long ms, int moreSwaths, List<VehiclePose> output)
    {
        ms = Math.Clamp(ms, 0, DurationMs);
        output.Add(PoseAt(ms));
        var last = SwathAt(ms) + moreSwaths;
        for (var i = SwathAt(ms); i <= last && i < _swaths.Length; i++)
        {
            var workEndMs = _swaths[i].StartMs + _swaths[i].WorkMs;
            if (workEndMs > ms) output.Add(PoseAt(workEndMs));
            if (i == last || i + 1 == _swaths.Length) return;
            for (var step = 1; step <= TurnPoints; step++)
            {
                var at = workEndMs + (_swaths[i + 1].StartMs - workEndMs) * step / TurnPoints;
                if (at > ms) output.Add(PoseAt(at));
            }
        }
    }

    /// <summary>The last swath started by a time.</summary>
    private int SwathAt(long ms)
    {
        int lo = 0, hi = _swaths.Length - 1;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (_swaths[mid].StartMs <= ms) lo = mid; else hi = mid - 1;
        }
        return lo;
    }

    /// <summary>A cubic Bézier curve from the end of one swath to the start of the next, leaving and arriving straight.</summary>
    private VehiclePose TurnPose(Swath from, Swath to, double side, double t)
    {
        double reachX = _directionX * side * _turnReachPx, reachY = _directionY * side * _turnReachPx;
        double x1 = from.ToX + reachX, y1 = from.ToY + reachY, x2 = to.FromX + reachX, y2 = to.FromY + reachY;
        var u = 1 - t;
        double a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
        double da = u * u, db = 2 * u * t, dc = t * t;
        var dx = da * (x1 - from.ToX) + db * (x2 - x1) + dc * (to.FromX - x2);
        var dy = da * (y1 - from.ToY) + db * (y2 - y1) + dc * (to.FromY - y2);
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1e-9) (dx, dy, length) = (_directionX * side, _directionY * side, 1);
        return new VehiclePose(a * from.ToX + b * x1 + c * x2 + d * to.FromX, a * from.ToY + b * y1 + c * y2 + d * to.FromY,
            dx / length, dy / length, false);
    }

    private static void ForEach(PixelSpans pixels, Action<int, int> action)
    {
        for (var y = pixels.Top; y < pixels.Bottom; y++)
        {
            var row = pixels.Row(y);
            for (var i = 0; i < row.Length; i += 2)
            for (var x = row[i]; x < row[i + 1]; x++)
                action(x, y);
        }
    }
}
