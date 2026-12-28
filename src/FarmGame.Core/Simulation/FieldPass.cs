using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;

namespace FarmGame.Core.Simulation;

/// <summary>
/// One vehicle's work on a job, one claimed strip after another, from its first claim until it leaves the job. When its
/// strip is finished, it keeps it until it claims the next one, which it may have to wait for (07, Following).
/// </summary>
public sealed class FieldPass
{
    private readonly GroundLayer _ground;
    private readonly double _drivingKmPerHour;

    /// <summary>How many pixels of each cover there were in the strips it claimed, indexed by cover.</summary>
    private readonly int[] _covers;

    private Strip _strip;

    /// <summary>The way to the strip from the one before, or null for the first strip.</summary>
    private Turn? _turn;

    /// <summary>When the work on the strip starts.</summary>
    private long _stripStartMs;

    private int _nextPiece;

    /// <param name="strip">The first strip it claimed.</param>
    /// <param name="startMs">When it gets there.</param>
    /// <param name="drivingKmPerHour">How fast the vehicle drives on fields without working.</param>
    internal FieldPass(FieldJob job, VehicleId vehicle, WorkingImplements implements, Strip strip, long startMs, double drivingKmPerHour, GroundLayer ground)
        : this(job, vehicle, implements, strip, startMs, drivingKmPerHour, ground, new int[Enum.GetValues<GroundCover>().Length]) => strip.AddCovers(ground, _covers);

    internal FieldPass(FieldPass other, FieldJob job, GroundLayer ground)
        : this(job, other.Vehicle, other.Implements, other._strip, other.StartMs, other._drivingKmPerHour, ground, [.. other._covers]) =>
        (_turn, _stripStartMs, _nextPiece) = (other._turn, other._stripStartMs, other._nextPiece);

    private FieldPass(FieldJob job, VehicleId vehicle, WorkingImplements implements, Strip strip, long startMs, double drivingKmPerHour, GroundLayer ground, int[] covers)
    {
        Job = job;
        Vehicle = vehicle;
        Implements = implements;
        _drivingKmPerHour = drivingKmPerHour;
        _ground = ground;
        _covers = covers;
        (_strip, _stripStartMs, StartMs) = (strip, startMs, startMs);
    }

    public FieldJob Job { get; }

    public VehicleId Vehicle { get; }

    public WorkingImplements Implements { get; }

    /// <summary>When it gets to its first strip. Stops between strips don't change it.</summary>
    public long StartMs { get; }

    /// <summary>What was wrong with the ground it has claimed so far.</summary>
    public WorkWarning? Warning => Implements.WarningFor(_covers);

    /// <summary>How fast it works its strip.</summary>
    public double SpeedKmPerHour => _strip.SpeedKmPerHour;

    /// <summary>The claimed ground.</summary>
    internal StripArea Claimed => _strip.Area;

    /// <summary>Whether all of the claimed ground is worked.</summary>
    internal bool IsStripFinished => _nextPiece == _strip.PieceCount;

    /// <summary>Where the strip ends.</summary>
    internal VehiclePose End => _strip.End;

    /// <summary>When the strip is finished.</summary>
    internal long StripEndMs => _stripStartMs + _strip.DurationMs;

    /// <summary>Where the vehicle is once it has started. It stays at the end of the strip.</summary>
    public VehiclePose PoseAt(long nowMs)
    {
        var ms = nowMs - _stripStartMs;
        return ms < 0 ? _turn!.PoseAt(ms + _turn.DurationMs) : _strip.PoseAt(ms);
    }

    /// <summary>Adds the way ahead to the end of the strip as points in map pixels, starting where the vehicle is.</summary>
    public void AddPathAhead(long nowMs, List<VehiclePose> output)
    {
        output.Add(PoseAt(nowMs));
        if (nowMs < _stripStartMs) _turn!.AddPathAhead(nowMs - _stripStartMs + _turn.DurationMs, output);
        if (nowMs < StripEndMs) output.Add(_strip.End);
    }

    /// <summary>How many pixels of the strip are worked at <paramref name="nowMs"/>.</summary>
    internal int WorkedPixelsAt(long nowMs) => _strip.Cells(0, _strip.PiecesDoneAt(nowMs - _stripStartMs)).Length;

    /// <summary>How the vehicle would turn to a strip from where another ends.</summary>
    internal Turn TurnTo(Strip strip, VehiclePose from) => new(from, strip.Start, Implements.Settings, _drivingKmPerHour, Job.Field.MetresPerPixel);

    /// <summary>Goes on to a strip it has claimed, once the one before is finished.</summary>
    internal void GoOnTo(Strip next, long nowMs)
    {
        Close();
        _turn = TurnTo(next, _strip.End);
        (_strip, _nextPiece) = (next, 0);
        _stripStartMs = nowMs + _turn.DurationMs;
        next.AddCovers(_ground, _covers);
    }

    /// <summary>Slows down so that the strip, which isn't started, ends after a time. As slow as it can if the time is null.</summary>
    internal void EndAfter(long? ms) => _strip = _strip.EndingAfter(ms - _stripStartMs, Implements.Settings.MinSpeedKmPerHour);

    /// <summary>Hands what is done of the strip over to the job, and the rest back.</summary>
    internal void Close() => Job.Close(_strip, _nextPiece);

    /// <summary>
    /// Applies the pieces the vehicle has finished by <paramref name="nowMs"/>. The ground under work is behind until
    /// this is called (03, Clock model). Returns whether any ground was worked.
    /// </summary>
    internal bool BringUpToDate(long nowMs)
    {
        var done = _strip.PiecesDoneAt(nowMs - _stripStartMs);
        if (done == _nextPiece) return false;
        _ground.Change(_strip.Cells(_nextPiece, done), Implements.Leaves);
        _nextPiece = done;
        return true;
    }

    internal IEnumerable<long> StateToHash() =>
        [Job.Id.Value, Vehicle.Value, StartMs, _stripStartMs, StripEndMs, _nextPiece, _strip.Area.AcrossFrom, _strip.Area.AcrossTo, _strip.Area.AlongFrom, _strip.Area.AlongTo];
}
