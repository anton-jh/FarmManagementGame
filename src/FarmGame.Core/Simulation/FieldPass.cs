using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Ground;

namespace FarmGame.Core.Simulation;

/// <summary>What makes a vehicle stop on a strip.</summary>
internal enum StopCause
{
    EndOfStrip,
    TankFull,
    Obstacle,
}

/// <summary>All there is to know about a vehicle's work on a job.</summary>
/// <param name="Turn">The way to the strip from the one before, or null for the first strip.</param>
/// <param name="Covers">How many pixels of each cover there were in the strips it claimed, indexed by cover.</param>
internal sealed record FieldPassState(
    VehicleId Vehicle, JobId Job, ValueList<ImplementId> Implements, StripState Strip, TurnState? Turn, long StartMs, long StripStartMs, long WorkingSinceMs,
    int NextPiece, int StopPiece, StopCause StopsFor, double DrivingKmPerHour, long GramsPerPixel, ValueList<int> Covers);

/// <summary>
/// One vehicle's work on a job, one claimed strip after another, from its first claim until it leaves the job. When its
/// strip is finished, it keeps it until it claims the next one, which it may have to wait for (07, Following). It can
/// also have to stop on the strip and go on later: for its tank (07, Emptying combines) or an obstacle (07, Blocking).
/// </summary>
public sealed class FieldPass
{
    /// <summary>More than grows anywhere. 10 tonnes.</summary>
    private const long MostGramsPerPixel = 10_000_000;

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

    /// <exception cref="InvalidDataException">The state isn't possible on this job's field.</exception>
    internal FieldPass(FieldPassState state, FieldJob job, WorkingImplements implements, FieldLines lines, GroundLayer ground)
        : this(job, state.Vehicle, implements, Strip.From(state.Strip, lines), state.StartMs, state.DrivingKmPerHour, state.GramsPerPixel, ground, [.. state.Covers])
    {
        (_turn, _stripStartMs, _nextPiece, _stopPiece, WorkingSinceMs, StopsFor) =
            (state.Turn is { } turn ? new Turn(turn) : null, state.StripStartMs, state.NextPiece, state.StopPiece, state.WorkingSinceMs, state.StopsFor);
        if (_nextPiece < 0 || _stopPiece < _nextPiece || _stopPiece > _strip.PieceCount) throw new InvalidDataException("A vehicle is further than its strip goes.");
        if (!(_drivingKmPerHour > 0) || !double.IsFinite(_drivingKmPerHour) || _gramsPerPixel is < 0 or > MostGramsPerPixel) throw new InvalidDataException("A vehicle's work has an impossible speed or yield.");
        if (_covers.Length != Enum.GetValues<GroundCover>().Length) throw new InvalidDataException("A vehicle's work has another number of ground covers than there are.");
    }

    private FieldPass(FieldJob job, VehicleId vehicle, WorkingImplements implements, Strip strip, long startMs, double drivingKmPerHour, long gramsPerPixel, GroundLayer ground, int[] covers)
    {
        Job = job;
        Vehicle = vehicle;
        Implements = implements;
        _drivingKmPerHour = drivingKmPerHour;
        _gramsPerPixel = gramsPerPixel;
        _ground = ground;
        _covers = covers;
        (_strip, _stripStartMs, StartMs, WorkingSinceMs) = (strip, startMs, startMs, startMs);
        _stopPiece = strip.PieceCount;
    }

    internal FieldPassState ToState() => new(
        Vehicle, Job.Id, Implements.Ids, _strip.ToState(), _turn?.ToState(), StartMs, _stripStartMs, WorkingSinceMs, _nextPiece, _stopPiece, StopsFor, _drivingKmPerHour, _gramsPerPixel, [.. _covers]);

    /// <summary>What a vehicle needs that does this, as things are now.</summary>
    /// <exception cref="InvalidDataException">The vehicle can't have it under way.</exception>
    internal void CheckVehicle(GrainContainer? tank, bool isWorking, long? nextEventMs, long nowMs)
    {
        if (Math.Abs((double)_stripStartMs) > FarmSimulation.MaxMs || isWorking && nextEventMs != StopMs) throw new InvalidDataException("A vehicle works on a strip at an impossible time.");
        if (isWorking && nowMs < _stripStartMs && _turn is null) throw new InvalidDataException("A vehicle works on a strip it hasn't come to.");
        if (Implements.CutsGrain && (tank is null || GrainGrams(_nextPiece, _stopPiece) > tank.RoomGrams)) throw new InvalidDataException("A combine is about to cut more grain than it has room for.");
    }

    public FieldJob Job { get; }

    public VehicleId Vehicle { get; }

    public WorkingImplements Implements { get; }

    /// <summary>When it gets to its first strip. Stops between strips don't change it.</summary>
    public long StartMs { get; }

    /// <summary>Since when it has worked without a wait on its strip.</summary>
    internal long WorkingSinceMs { get; set; }

    /// <summary>What it will stop for next.</summary>
    internal StopCause StopsFor { get; private set; }

    /// <summary>What was wrong with the ground it has claimed so far.</summary>
    public WorkWarning? Warning => Implements.WarningFor(_covers);

    /// <summary>How fast it works its strip.</summary>
    public double SpeedKmPerHour => _strip.SpeedKmPerHour;

    /// <summary>The claimed ground.</summary>
    internal StripArea Claimed => _strip.Area;

    internal int ClaimedPixels => _strip.PixelCount;

    /// <summary>Whether all of the claimed ground is worked.</summary>
    internal bool IsStripFinished => _nextPiece == _strip.PieceCount;

    /// <summary>Where the strip ends.</summary>
    internal VehiclePose End => _strip.End;

    /// <summary>When the strip is finished, or null if it has to stop before that and nobody knows for how long.</summary>
    internal long? StripEndMs => _stopPiece == _strip.PieceCount ? StopMs : null;

    /// <summary>When it stops: at the end of the strip, where its tank is full or before an obstacle.</summary>
    internal long StopMs => _stripStartMs + StartOfPieceMs(_stopPiece);

    /// <summary>Whether it can work any more of the strip before it has to stop.</summary>
    internal bool CanGoOn => _stopPiece > _nextPiece;

    /// <summary>Where it will be when it stops.</summary>
    internal VehiclePose StopPose => PoseBefore(_stopPiece);

    /// <summary>Where it has to be to go on with the strip.</summary>
    internal VehiclePose StripPose => PoseBefore(_nextPiece);

    /// <summary>Where the vehicle is once it has started. It stays where it stops.</summary>
    public VehiclePose PoseAt(long nowMs)
    {
        var ms = nowMs - _stripStartMs;
        return ms < 0 ? _turn!.PoseAt(ms + _turn.DurationMs) : nowMs < StopMs ? _strip.PoseAt(ms) : StopPose;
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
    /// Plans where to stop on the strip, once it is up to date: before the first piece with an obstacle in it, or after
    /// the last one whose grain still fits into the tank. A piece is never cut in two, so one that is under way is finished.
    /// </summary>
    internal void PlanStop(GrainContainer? tank, IEnumerable<FieldSpot> obstacles, long nowMs)
    {
        var isInPiece = nowMs > _stripStartMs + StartOfPieceMs(_nextPiece) && nowMs < StopMs;
        var firstToStopAt = isInPiece ? _nextPiece + 1 : _nextPiece;
        (_stopPiece, StopsFor) = (_strip.PieceCount, StopCause.EndOfStrip);
        foreach (var (_, pose) in obstacles)
            if (_strip.PieceAt(pose.XPx, pose.YPx) is { } piece && piece >= firstToStopAt && piece < _stopPiece) (_stopPiece, StopsFor) = (piece, StopCause.Obstacle);
        if (!Implements.CutsGrain) return;

        var roomGrams = tank!.RoomGrams;
        var fits = _nextPiece;
        while (fits < _stopPiece && (roomGrams -= GrainGrams(fits, fits + 1)) >= 0) fits++;
        if (fits < _stopPiece) (_stopPiece, StopsFor) = (fits, StopCause.TankFull);
    }

    /// <summary>Whether something at this pose is what it has to stop for.</summary>
    internal bool IsStoppedBy(VehiclePose obstacle) => StopsFor == StopCause.Obstacle && _strip.PieceAt(obstacle.XPx, obstacle.YPx) == _stopPiece;

    /// <summary>Whether something at this pose stands on what is still to be worked of the strip.</summary>
    internal bool IsAhead(VehiclePose pose) => _strip.PieceAt(pose.XPx, pose.YPx) >= _nextPiece;

    /// <summary>Goes on where it stopped, from a time when it is there.</summary>
    internal void GoOnFrom(long ms) => _stripStartMs = ms - StartOfPieceMs(_nextPiece);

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

    private int PiecesDoneAt(long nowMs) => Math.Clamp(_strip.PiecesDoneAt(nowMs - _stripStartMs), _nextPiece, _stopPiece);

    private VehiclePose PoseBefore(int piece) => _strip.PoseAt(StartOfPieceMs(piece)) with { IsWorking = false };

    private long StartOfPieceMs(int piece) => piece == 0 ? 0 : _strip.PieceEndMs(piece - 1);

    /// <summary>What pieces that aren't worked yet will give.</summary>
    private long GrainGrams(int from, int to)
    {
        var pixels = 0L;
        foreach (var cell in _strip.Cells(from, to))
            if (Implements.CutsGrainOf(_ground.Cells[cell])) pixels++;
        return pixels * _gramsPerPixel;
    }

    internal IEnumerable<long> StateToHash() =>
        [Job.Id.Value, Vehicle.Value, StartMs, WorkingSinceMs, _stripStartMs, StopMs, _nextPiece, _strip.Area.AcrossFrom, _strip.Area.AcrossTo, _strip.Area.AlongFrom, _strip.Area.AlongTo];
}
