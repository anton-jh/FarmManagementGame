using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Ground;

namespace FarmGame.Core.Simulation;

/// <summary>
/// One vehicle's work on a job, one claimed strip after another, from its first claim until it leaves the job. When its
/// strip is finished, it keeps it until it claims the next one, which it may have to wait for (07, Following). It can
/// also have to stop on the strip, once its tank is full (07, Emptying combines).
/// </summary>
public sealed class FieldPass
{
    private readonly GroundLayer _ground;
    private readonly double _drivingKmPerHour;
    private readonly long _gramsPerPixel;

    /// <summary>How many pixels of each cover there were in the strips it claimed, indexed by cover.</summary>
    private readonly int[] _covers;

    private Strip _strip;

    /// <summary>The way to the strip from the one before, or null for the first strip.</summary>
    private Turn? _turn;

    /// <summary>When the work on the strip starts.</summary>
    private long _stripStartMs;

    private int _nextPiece;

    /// <summary>The piece it doesn't go on to, or the number of pieces if it can finish the strip.</summary>
    private int _stopPiece;

    /// <param name="strip">The first strip it claimed.</param>
    /// <param name="startMs">When it gets there.</param>
    /// <param name="drivingKmPerHour">How fast the vehicle drives on fields without working.</param>
    /// <param name="gramsPerPixel">The grain a pixel of ripe crop gives.</param>
    internal FieldPass(FieldJob job, VehicleId vehicle, WorkingImplements implements, Strip strip, long startMs, double drivingKmPerHour, long gramsPerPixel, GroundLayer ground)
        : this(job, vehicle, implements, strip, startMs, drivingKmPerHour, gramsPerPixel, ground, new int[Enum.GetValues<GroundCover>().Length]) => strip.AddCovers(ground, _covers);

    internal FieldPass(FieldPass other, FieldJob job, GroundLayer ground)
        : this(job, other.Vehicle, other.Implements, other._strip, other.StartMs, other._drivingKmPerHour, other._gramsPerPixel, ground, [.. other._covers]) =>
        (_turn, _stripStartMs, _nextPiece, _stopPiece) = (other._turn, other._stripStartMs, other._nextPiece, other._stopPiece);

    private FieldPass(FieldJob job, VehicleId vehicle, WorkingImplements implements, Strip strip, long startMs, double drivingKmPerHour, long gramsPerPixel, GroundLayer ground, int[] covers)
    {
        Job = job;
        Vehicle = vehicle;
        Implements = implements;
        _drivingKmPerHour = drivingKmPerHour;
        _gramsPerPixel = gramsPerPixel;
        _ground = ground;
        _covers = covers;
        (_strip, _stripStartMs, StartMs) = (strip, startMs, startMs);
        _stopPiece = strip.PieceCount;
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

    /// <summary>When the strip is finished, or null if it has to stop before that and nobody knows for how long.</summary>
    internal long? StripEndMs => _stopPiece == _strip.PieceCount ? StopMs : null;

    /// <summary>When it stops: at the end of the strip, or where its tank is full.</summary>
    internal long StopMs => _stripStartMs + (_stopPiece == 0 ? 0 : _strip.PieceEndMs(_stopPiece - 1));

    /// <summary>Where the vehicle is once it has started. It stays where it stops.</summary>
    public VehiclePose PoseAt(long nowMs)
    {
        var ms = nowMs - _stripStartMs;
        return ms < 0 ? _turn!.PoseAt(ms + _turn.DurationMs) : nowMs < StopMs ? _strip.PoseAt(ms) : _strip.PoseAt(StopMs - _stripStartMs) with { IsWorking = false };
    }

    /// <summary>Adds the way ahead to the end of the strip as points in map pixels, starting where the vehicle is.</summary>
    public void AddPathAhead(long nowMs, List<VehiclePose> output)
    {
        output.Add(PoseAt(nowMs));
        if (nowMs < _stripStartMs) _turn!.AddPathAhead(nowMs - _stripStartMs + _turn.DurationMs, output);
        if (PiecesDoneAt(nowMs) < _strip.PieceCount) output.Add(_strip.End);
    }

    /// <summary>How many pixels of the strip are worked at <paramref name="nowMs"/>.</summary>
    internal int WorkedPixelsAt(long nowMs) => _strip.Cells(0, PiecesDoneAt(nowMs)).Length;

    /// <summary>How the vehicle would turn to a strip from where another ends.</summary>
    internal Turn TurnTo(Strip strip, VehiclePose from) => new(from, strip.Start, Implements.Settings, _drivingKmPerHour, Job.Field.MetresPerPixel);

    /// <summary>Goes on to a strip it has claimed, once the one before is finished.</summary>
    internal void GoOnTo(Strip next, long nowMs)
    {
        Close();
        _turn = TurnTo(next, _strip.End);
        (_strip, _nextPiece, _stopPiece) = (next, 0, next.PieceCount);
        _stripStartMs = nowMs + _turn.DurationMs;
        next.AddCovers(_ground, _covers);
    }

    /// <summary>Slows down so that the strip, which isn't started, ends after a time. As slow as it can if the time is null.</summary>
    internal void EndAfter(long? ms) => _strip = _strip.EndingAfter(ms - _stripStartMs, Implements.Settings.MinSpeedKmPerHour);

    /// <summary>Hands what is done of the strip over to the job, and the rest back.</summary>
    internal void Close() => Job.Close(_strip, _nextPiece);

    /// <summary>
    /// Plans to stop after the last piece whose grain still fits into the tank (07, Emptying combines). A piece is never
    /// cut in two.
    /// </summary>
    internal void StopWhenFull(GrainContainer tank)
    {
        if (!Implements.CutsGrain) return;
        var roomGrams = tank.RoomGrams;
        _stopPiece = _nextPiece;
        while (_stopPiece < _strip.PieceCount && (roomGrams -= GrainGrams(_stopPiece, _stopPiece + 1)) >= 0) _stopPiece++;
    }

    /// <summary>
    /// Applies the pieces the vehicle has finished by <paramref name="nowMs"/>. The ground under work and the tank are
    /// behind until this is called (03, Clock model). Returns whether any ground was worked.
    /// </summary>
    /// <param name="tank">Where the grain goes. A vehicle that cuts any has one.</param>
    internal bool BringUpToDate(long nowMs, GrainContainer? tank)
    {
        var done = PiecesDoneAt(nowMs);
        if (done == _nextPiece) return false;
        if (Implements.CutsGrain) tank!.Add(GrainGrams(_nextPiece, done));
        _ground.Change(_strip.Cells(_nextPiece, done), Implements.Leaves);
        _nextPiece = done;
        return true;
    }

    private int PiecesDoneAt(long nowMs) => Math.Min(_stopPiece, _strip.PiecesDoneAt(nowMs - _stripStartMs));

    /// <summary>What pieces that aren't worked yet will give.</summary>
    private long GrainGrams(int from, int to)
    {
        var pixels = 0L;
        foreach (var cell in _strip.Cells(from, to))
            if (Implements.CutsGrainOf(_ground.Cells[cell])) pixels++;
        return pixels * _gramsPerPixel;
    }

    internal IEnumerable<long> StateToHash() =>
        [Job.Id.Value, Vehicle.Value, StartMs, _stripStartMs, StopMs, _nextPiece, _strip.Area.AcrossFrom, _strip.Area.AcrossTo, _strip.Area.AlongFrom, _strip.Area.AlongTo];
}
