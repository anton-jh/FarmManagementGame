using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Simulation;

/// <summary>What a vehicle finds when it wants its next strip.</summary>
internal enum NextStrip
{
    Claimed,

    /// <summary>The job before hasn't finished the ground yet.</summary>
    NotReady,

    /// <summary>Its implements can't work the ground, such as a crop that isn't ripe.</summary>
    CantBeWorked,

    /// <summary>No ground is left to claim.</summary>
    NoneLeft,
}

/// <summary>All there is to know about a field, apart from its ground.</summary>
/// <param name="GrownMs">When it has grown into <paramref name="GrowsInto"/>. Null if it doesn't grow, and so is the other.</param>
/// <param name="Passes">In the order they started.</param>
internal sealed record FarmFieldState(FieldId Id, GroundCover? GrowsInto, long? GrownMs, ValueList<FieldJobState> Jobs, ValueList<FieldPassState> Passes);

/// <summary>A field during a game: its jobs, and what grows on it. Its ground belongs to the pixels.</summary>
public sealed class FarmField : IEventHandler
{
    private readonly FarmSimulation _farm;
    private readonly FieldLines _lines;
    private readonly ValueList<GrowthRule> _growthRules;
    private readonly List<FieldJob> _jobs = [];
    private readonly List<FieldPass> _passes = [];

    private FarmField(FarmSimulation farm, LandField land, ValueList<GrowthRule> growthRules) => (_farm, Pixels, _lines, _growthRules) = (farm, land.Pixels, land.Lines, growthRules);

    internal FarmField(FarmSimulation farm, LandField land, ValueList<GrowthRule> growthRules, GroundCover startCover)
        : this(farm, land, growthRules)
    {
        _farm.Ground.Set(_lines.Cells, startCover);
        StartGrowth(0);
    }

    /// <summary>The farm's implements have to be there already.</summary>
    /// <exception cref="InvalidDataException">The state isn't possible on this field.</exception>
    internal FarmField(FarmSimulation farm, LandField land, ValueList<GrowthRule> growthRules, FarmFieldState state)
        : this(farm, land, growthRules)
    {
        if (state.Id != land.Pixels.Field.Id) throw new InvalidDataException($"There is {state.Id} where {land.Pixels.Field.Id} should be.");
        if (state.GrowsInto is null != state.GrownMs is null || state.GrowsInto == GroundCover.Unfarmed || state.GrownMs < farm.NowMs) throw new InvalidDataException($"The growth on {state.Id} isn't possible.");
        GrowsInto = state.GrowsInto;
        _jobs.AddRange(state.Jobs.Select(j => new FieldJob(j, this, _lines)));
        foreach (var pass in state.Passes)
        {
            var implements = pass.Implements.Select(i => farm.Implement(i)?.Implement).ToList();
            if (Job(pass.Job) is not { } job || implements.Count == 0 || implements.Any(i => i?.Work is null)) throw new InvalidDataException($"Work on {state.Id} has no job or no implements that can do it.");
            _passes.Add(new FieldPass(pass, job, new WorkingImplements(implements!), _lines, farm.Ground));
        }
        foreach (var job in _jobs) job.CheckGround();
        if (state.GrownMs is { } grownMs) _farm.Events.Schedule(grownMs, this);
    }

    internal FarmFieldState ToState() => new(Pixels.Field.Id, GrowsInto, GrownMs, _jobs.Select(j => j.ToState()).ToValueList(), _passes.Select(p => p.ToState()).ToValueList());

    public FieldPixels Pixels { get; }

    /// <summary>What is to be done on the field, in order. Only the first and those that follow the one before are worked on.</summary>
    public IReadOnlyList<FieldJob> Jobs => _jobs;

    /// <summary>The work under way, one for each vehicle, in the order they started.</summary>
    public IReadOnlyList<FieldPass> Passes => _passes;

    internal int PixelCount => _lines.Cells.Length;

    internal double MetresPerPixel => _lines.MetresPerPixel;

    internal FieldLines Lines => _lines;

    /// <summary>What the field is growing into, if it is.</summary>
    public GroundCover? GrowsInto { get; private set; }

    /// <summary>When the field has grown, if it is growing.</summary>
    public long? GrownMs => _farm.Events.NextMs(this);

    EventOrder IEventHandler.Order => new(EventPhase.Fields, Pixels.Field.Id.Value);

    public override string ToString() => Pixels.Field.Name;

    /// <summary>Whether a position in map pixels is on the field.</summary>
    public bool Has(double xPx, double yPx) => Pixels.Pixels.Contains((int)Math.Floor(xPx), (int)Math.Floor(yPx));

    public FieldJob? Job(JobId id) => _jobs.Find(j => j.Id == id);

    /// <summary>Adds a job at the end, or right behind another one if <see cref="ProblemWithAddingBehind"/> has nothing against it.</summary>
    internal void AddJob(JobId id, JobStart start, FieldJob? behind = null) =>
        _jobs.Insert(behind is null ? _jobs.Count : _jobs.IndexOf(behind) + 1, new FieldJob(id, start, this, _lines));

    /// <summary>Why no job can be added right behind this one, or null if one can.</summary>
    internal string? ProblemWithAddingBehind(FieldJob job) => ProblemWithPlace(_jobs.IndexOf(job) + 1);

    /// <summary>Why a job that hasn't started can't be in a place, counted from 0, or null if it can.</summary>
    private string? ProblemWithPlace(int position) => _jobs.FindLastIndex(j => j.IsStarted) >= position ? "A job that has started comes first." : null;

    /// <summary>The job that has to finish ground before this one can work it, or null if it is the first.</summary>
    public FieldJob? JobBefore(FieldJob job) => _jobs.IndexOf(job) is > 0 and var place ? _jobs[place - 1] : null;

    /// <summary>The job that comes after this one, or null if it is the last.</summary>
    internal FieldJob? JobAfter(FieldJob job) => _jobs.IndexOf(job) + 1 is var place && place < _jobs.Count ? _jobs[place] : null;

    /// <summary>Moves a job that hasn't started, or returns why it can't be.</summary>
    internal string? MoveJob(FieldJob job, int position)
    {
        if (job.IsStarted) return "The job has already started.";
        if (position < 0 || position >= _jobs.Count) return $"The field has no place {position}.";
        if (ProblemWithPlace(position) is { } problem) return problem;
        _jobs.Remove(job);
        _jobs.Insert(position, job);
        WakeWaiting();
        return null;
    }

    /// <summary>Takes a job away, whether or not it is done. Work under way ends when its vehicles are told.</summary>
    internal void RemoveJob(FieldJob job)
    {
        _jobs.Remove(job);
        WakeWaiting();
    }

    /// <summary>
    /// Claims a vehicle's first strip of a job, if there is one and its implements can work all the ground that is ready.
    /// Otherwise returns null and what the vehicle has to wait for. Has to be followed by <see cref="Start"/>.
    /// </summary>
    internal Strip? ClaimFirst(FieldJob job, WorkingImplements implements, VehiclePose from, out WaitReason reason)
    {
        reason = WaitReason.OtherWorkFirst;
        var readyTo = ReadyTo(job);
        if (!job.CanClaim(implements.Settings.WidthMetres, readyTo)) return null;

        Span<int> counts = stackalloc int[byte.MaxValue + 1];
        job.CountCovers(_farm.Ground, counts, readyTo);
        if (implements.CanWork(counts)) return job.Claim(implements.Settings, from, readyTo);
        reason = WaitReason.GroundNotReady;
        return null;
    }

    /// <summary>Starts a vehicle's work with the strip it has just claimed.</summary>
    /// <param name="arrivalMs">When it gets to the strip.</param>
    internal FieldPass Start(FieldJob job, Vehicle vehicle, WorkingImplements implements, Strip strip, long arrivalMs)
    {
        var pass = new FieldPass(job, vehicle.Id, implements, strip, arrivalMs, vehicle.FieldSpeedKmPerHour, _farm.Grain.GramsPerPixel(MetresPerPixel), _farm.Ground);
        _passes.Add(pass);
        PlanStop(pass, _farm.NowMs);
        SlowDownIfNeeded(pass);
        WakeWaiting();
        return pass;
    }

    /// <summary>Claims the next strip for a vehicle that has finished its last one, and sends it there.</summary>
    internal NextStrip GoOn(FieldPass pass, long nowMs)
    {
        BringUpToDate(nowMs);
        var strip = pass.Job.Claim(pass.Implements.Settings, pass.End, ReadyTo(pass.Job));
        if (strip is not null)
        {
            Span<int> counts = stackalloc int[byte.MaxValue + 1];
            counts.Clear();
            strip.AddCovers(_farm.Ground, counts);
            if (!pass.Implements.CanMeet(counts))
            {
                pass.Job.Close(strip, 0);
                return NextStrip.CantBeWorked;
            }
            pass.GoOnTo(strip, nowMs);
            PlanStop(pass, nowMs);
            SlowDownIfNeeded(pass);
        }
        // The strip it finished may be what a job that follows waits for, and the one it claimed the last there was.
        WakeWaiting();
        return strip is not null ? NextStrip.Claimed : pass.Job.HasGroundToClaim ? NextStrip.NotReady : NextStrip.NoneLeft;
    }

    /// <summary>Ends a vehicle's work on its job, whether or not the strip is finished.</summary>
    internal void Release(FieldPass pass, long nowMs)
    {
        BringUpToDate(nowMs);
        pass.Close();
        _passes.Remove(pass);
        if (pass.Job.IsDone) _jobs.Remove(pass.Job);
        StartGrowth(nowMs);
        WakeWaiting();
    }

    /// <summary>Applies the work done by <paramref name="nowMs"/>. Working any of the field ends what grows there.</summary>
    internal void BringUpToDate(long nowMs)
    {
        var isWorked = false;
        foreach (var pass in _passes) isWorked |= pass.BringUpToDate(nowMs, _farm.Vehicle(pass.Vehicle).Tank);
        if (!isWorked || GrowsInto is null) return;
        GrowsInto = null;
        _farm.Events.Cancel(this);
    }

    /// <summary>The field has grown.</summary>
    void IEventHandler.Handle(long nowMs)
    {
        BringUpToDate(nowMs);
        if (GrowsInto is not { } grown) return;
        _farm.Ground.Set(_lines.Cells, grown);
        GrowsInto = null;
        StartGrowth(nowMs);
        WakeWaiting();
    }

    internal IEnumerable<long> StateToHash() =>
        [Pixels.Field.Id.Value, GrownMs ?? -1, .. _jobs.SelectMany(j => j.StateToHash()), .. _passes.SelectMany(p => p.StateToHash())];

    /// <summary>Works out where a vehicle has to stop on its strip as things are now.</summary>
    internal void PlanStop(FieldPass pass, long nowMs)
    {
        var vehicle = _farm.Vehicle(pass.Vehicle);
        var plannedMs = pass.StopsFor == StopCause.TankFull ? pass.StopMs : (long?)null;
        pass.PlanStop(vehicle.Tank, _farm.Trailers.ObstaclesOn(Pixels.Field.Id, vehicle), nowMs);
        if (pass.StopsFor == StopCause.TankFull && pass.StopMs != plannedMs) _farm.Support.Wake(pass.Job.Id);
        _farm.WakeVehiclesWaitingFor((other, step) => step is SupportJob && other.StandsAt is { } spot && spot.Field == Pixels.Field.Id && pass.IsAhead(spot.Pose));
    }

    /// <summary>
    /// Something has stopped on the field or left it: vehicles in their strips find out where they have to stop now
    /// (07, Blocking).
    /// </summary>
    internal void ReplanStops(long nowMs)
    {
        BringUpToDate(nowMs);
        foreach (var pass in _passes)
        {
            var vehicle = _farm.Vehicle(pass.Vehicle);
            switch (vehicle.Activity)
            {
                case Working:
                    PlanStop(pass, nowMs);
                    _farm.Events.Schedule(pass.StopMs, vehicle);
                    break;
                case Driving { ToTrailer: null }:
                    PlanStop(pass, nowMs);
                    break;
                case Standing { Reason: WaitReason.Blocked }:
                    _farm.Events.Schedule(nowMs, vehicle);
                    break;
            }
        }
    }

    /// <summary>Whether something at this pose stands on ground that a vehicle has claimed and still has to work.</summary>
    internal bool IsInTheWay(VehiclePose pose, long nowMs)
    {
        BringUpToDate(nowMs);
        return _passes.Exists(p => p.IsAhead(pose));
    }

    /// <summary>When a vehicle that waits on the field for ground will probably get it, or null if nobody knows.</summary>
    internal long? ReadyMs(FieldPass pass) => JobBefore(pass.Job) is { } before && pass.Job.NextReachOf(pass) is { } reach ? OutlookOf(before).ReadyMs(reach) : null;

    /// <summary>
    /// How far across the field a job's ground may be claimed: what the job before has finished, if this one follows it,
    /// apart from the gap it has to leave.
    /// </summary>
    internal long ReadyTo(FieldJob job)
    {
        if (JobBefore(job) is not { } before) return StripLedger.Everywhere;
        if (job.Start != JobStart.Following) return long.MinValue;
        var finishedTo = before.FinishedTo;
        return finishedTo == StripLedger.Everywhere ? finishedTo : finishedTo - GapBehind(before);
    }

    /// <summary>How far the job that follows this one stays back, so that support vehicles have room to wait (07, Following).</summary>
    private long GapBehind(FieldJob job) =>
        _farm.Support.IsSupported(job.Id) ? (long)(_farm.SupportRules.GapPasses * WidestPassMetres(job) * _lines.UnitsPerMetre) : 0;

    /// <summary>The widest that any vehicle would work that has the job in its queue. 0 if there is none.</summary>
    internal double WidestPassMetres(FieldJob job)
    {
        double widest = 0;
        foreach (var vehicle in _farm.Vehicles)
            foreach (var step in vehicle.Steps)
                if (step is WorkField work && work.Job == job.Id && vehicle.FieldWork.WorkingWidthMetres(work) is { } width) widest = Math.Max(widest, width);
        return widest;
    }

    /// <summary>Slows a vehicle down on its strip if the ground it needs next wouldn't be finished when it gets to the end (07, Following).</summary>
    private void SlowDownIfNeeded(FieldPass pass)
    {
        if (JobBefore(pass.Job) is not { } before || pass.Job.NextReachOf(pass) is not { } reach || reach <= ReadyTo(pass.Job)) return;
        pass.EndAfter(OutlookOf(before).ReadyMs(reach));
    }

    private JobOutlook OutlookOf(FieldJob job) => job.Outlook(GapBehind(job), JobBefore(job) is { } before ? OutlookOf(before) : null, _farm.NowMs);

    /// <summary>Lets vehicles look again that wait for work here they can do now or that is gone, or for a job that is gone.</summary>
    internal void WakeWaiting() => _farm.WakeVehiclesWaitingFor((vehicle, step) => step switch
    {
        WorkField work when work.Field == Pixels.Field.Id =>
            Job(work.Job) is not { HasGroundToClaim: true } job || vehicle.FieldWork.WorkingWidthMetres(work) is { } width && job.CanClaim(width, ReadyTo(job)),
        WaitForJob wait when wait.Field == Pixels.Field.Id => Job(wait.Job) is null,
        WaitForTrailer wait => wait.Field == Pixels.Field.Id,
        SupportJob support when support.Field == Pixels.Field.Id => Job(support.Job) is null,
        _ => false,
    });

    /// <summary>Growth starts once the whole field has the same cover.</summary>
    private void StartGrowth(long nowMs)
    {
        if (GrowsInto is not null || PixelCount == 0) return;
        var ground = _farm.Ground.Cells;
        var cover = ground[_lines.Cells[0]];
        if (_growthRules.FirstOrDefault(r => r.From == cover) is not { } rule) return;
        foreach (var cell in _lines.Cells)
            if (ground[cell] != cover) return;
        GrowsInto = rule.Becomes;
        _farm.Events.Schedule(nowMs + (long)Math.Ceiling(rule.Hours * 3_600_000), this);
    }
}
