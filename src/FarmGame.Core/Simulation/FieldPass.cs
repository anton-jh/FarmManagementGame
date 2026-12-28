using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;

namespace FarmGame.Core.Simulation;

/// <summary>One vehicle's work on a job, one claimed strip after another, from its first claim until it leaves the job.</summary>
public sealed class FieldPass
{
    private readonly GroundLayer _ground;
    private readonly double _drivingKmPerHour;
    private Strip _strip;

    /// <summary>The way to the strip from the one before, or null for the first strip.</summary>
    private Turn? _turn;

    /// <summary>When the work on the strip starts, or null while the vehicle is on its way to the first one.</summary>
    private long? _stripStartMs;

    private int _nextPiece;

    /// <param name="drivingKmPerHour">How fast the vehicle drives on fields without working.</param>
    internal FieldPass(FieldJob job, VehicleId vehicle, WorkingImplements implements, WorkWarning? warning, Strip strip, double drivingKmPerHour, GroundLayer ground)
    {
        Job = job;
        Vehicle = vehicle;
        Implements = implements;
        Warning = warning;
        _strip = strip;
        _drivingKmPerHour = drivingKmPerHour;
        _ground = ground;
    }

    internal FieldPass(FieldPass other, FieldJob job, GroundLayer ground)
        : this(job, other.Vehicle, other.Implements, other.Warning, other._strip, other._drivingKmPerHour, ground) =>
        (_turn, _stripStartMs, _nextPiece) = (other._turn, other._stripStartMs, other._nextPiece);

    public FieldJob Job { get; }

    public VehicleId Vehicle { get; }

    public WorkingImplements Implements { get; }

    /// <summary>What was wrong with the ground when the vehicle joined the job.</summary>
    public WorkWarning? Warning { get; }

    /// <summary>The claimed ground.</summary>
    internal StripArea Claimed => _strip.Area;

    /// <summary>Where the work starts.</summary>
    internal VehiclePose Start => _strip.Start;

    /// <summary>When the strip is finished.</summary>
    internal long StripEndMs => _stripStartMs!.Value + _strip.DurationMs;

    /// <summary>Where the vehicle is once it has started.</summary>
    public VehiclePose PoseAt(long nowMs)
    {
        var ms = nowMs - _stripStartMs!.Value;
        return ms < 0 ? _turn!.PoseAt(ms + _turn.DurationMs) : _strip.PoseAt(ms);
    }

    /// <summary>Adds the way ahead to the end of the strip as points in map pixels, starting where the vehicle is.</summary>
    public void AddPathAhead(long nowMs, List<VehiclePose> output)
    {
        output.Add(PoseAt(nowMs));
        if (nowMs < _stripStartMs) _turn!.AddPathAhead(nowMs - _stripStartMs.Value + _turn.DurationMs, output);
        if (nowMs < StripEndMs) output.Add(_strip.End);
    }

    /// <summary>How many pixels of the strip are worked at <paramref name="nowMs"/>.</summary>
    internal int WorkedPixelsAt(long nowMs) => _strip.Cells(0, PiecesDoneAt(nowMs)).Length;

    /// <summary>The vehicle has reached the first strip.</summary>
    internal void Begin(long nowMs) => _stripStartMs = nowMs;

    /// <summary>Claims the next strip and turns to it, once this one is finished. False if there is none.</summary>
    internal bool TryTurnToNext(long nowMs)
    {
        if (Job.Claim(Implements.Settings, _strip.End) is not { } next) return false;
        Close();
        _turn = new Turn(_strip.End, next.Start, Implements.Settings, _drivingKmPerHour, Job.Field.MetresPerPixel);
        (_strip, _nextPiece) = (next, 0);
        _stripStartMs = nowMs + _turn.DurationMs;
        return true;
    }

    /// <summary>Hands what is done of the strip over to the job, and the rest back.</summary>
    internal void Close() => Job.Close(_strip, _nextPiece);

    /// <summary>
    /// Applies the pieces the vehicle has finished by <paramref name="nowMs"/>. The ground under work is behind until
    /// this is called (03, Clock model). Returns whether any ground was worked.
    /// </summary>
    internal bool BringUpToDate(long nowMs)
    {
        var done = PiecesDoneAt(nowMs);
        if (done == _nextPiece) return false;
        _ground.Change(_strip.Cells(_nextPiece, done), Implements.Leaves);
        _nextPiece = done;
        return true;
    }

    internal IEnumerable<long> StateToHash() =>
        [Job.Id.Value, Vehicle.Value, _stripStartMs ?? -1, _nextPiece, _strip.Area.AcrossFrom, _strip.Area.AcrossTo, _strip.Area.AlongFrom, _strip.Area.AlongTo];

    private int PiecesDoneAt(long nowMs) => _stripStartMs is { } start ? _strip.PiecesDoneAt(nowMs - start) : 0;
}
