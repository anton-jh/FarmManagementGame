using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;

namespace FarmGame.Core.Simulation;

/// <summary>A field during a game: its jobs, and what grows on it. Its ground belongs to the pixels.</summary>
public sealed class FarmField : IEventHandler
{
    private readonly FarmSimulation _farm;
    private readonly int[] _cells;
    private readonly ValueList<GrowthRule> _growthRules;
    private readonly List<FieldJob> _jobs = [];

    /// <summary>The plans over the whole field so far. They never change, so copies share them.</summary>
    private readonly Dictionary<PassSettings, FieldPassPlan> _wholePlans;
    private GrowthRule? _growth;

    internal FarmField(FarmSimulation farm, FieldPixels pixels, GroundCover startCover, ValueList<GrowthRule> growthRules)
    {
        _farm = farm;
        Pixels = pixels;
        _cells = FieldCells.Of(pixels.Pixels, farm.World.WidthPx);
        _growthRules = growthRules;
        _wholePlans = [];
        _farm.Ground.Set(_cells, startCover);
        StartGrowth(0);
    }

    internal FarmField(FarmField other, FarmSimulation farm)
    {
        _farm = farm;
        Pixels = other.Pixels;
        _cells = other._cells;
        _growthRules = other._growthRules;
        _wholePlans = new Dictionary<PassSettings, FieldPassPlan>(other._wholePlans);
        _growth = other._growth;
        _jobs.AddRange(other._jobs.Select(j => new FieldJob(j, this)));
        if (other.Pass is { } pass) Pass = new FieldPass(pass, _jobs[other._jobs.IndexOf(pass.Job)], farm.Ground);
        if (other.GrownMs is { } grownMs) _farm.Events.Schedule(grownMs, this);
    }

    public FieldPixels Pixels { get; }

    /// <summary>What is to be done on the field, one after the other. Only the first is worked on.</summary>
    public IReadOnlyList<FieldJob> Jobs => _jobs;

    /// <summary>The work under way, if any. One vehicle works the field at a time.</summary>
    public FieldPass? Pass { get; private set; }

    /// <summary>What the field is growing into, if it is.</summary>
    public GroundCover? GrowsInto => _growth?.Becomes;

    /// <summary>When the field has grown, if it is growing.</summary>
    public long? GrownMs => _farm.Events.NextMs(this);

    EventOrder IEventHandler.Order => new(EventPhase.Fields, Pixels.Field.Id.Value);

    public override string ToString() => Pixels.Field.Name;

    public FieldJob? Job(JobId id) => _jobs.Find(j => j.Id == id);

    internal void AddJob(JobId id) => _jobs.Add(new FieldJob(id, this));

    /// <summary>Moves a job that hasn't started, or returns why it can't be.</summary>
    internal string? MoveJob(FieldJob job, int position)
    {
        if (job.IsStarted) return "The job has already started.";
        if (position < 0 || position >= _jobs.Count) return $"The field has no place {position}.";
        if (_jobs.FindLastIndex(j => j.IsStarted) >= position) return "A job that has started comes first.";
        _jobs.Remove(job);
        _jobs.Insert(position, job);
        WakeWaiting();
        return null;
    }

    /// <summary>Takes a job away, whether or not it is done. A pass under way ends when its vehicle is told.</summary>
    internal void RemoveJob(FieldJob job)
    {
        _jobs.Remove(job);
        WakeWaiting();
    }

    /// <summary>
    /// Reserves the field for a vehicle and plans its way, if the job is next and its implements can work all the ground
    /// that is left. Otherwise returns null and what the vehicle has to wait for.
    /// </summary>
    internal FieldPass? TryClaim(FieldJob job, VehicleId vehicle, WorkingImplements implements, out WaitReason reason)
    {
        reason = WaitReason.OtherWorkFirst;
        if (Pass is not null || _jobs[0] != job) return null;

        reason = WaitReason.GroundNotReady;
        Span<int> counts = stackalloc int[byte.MaxValue + 1];
        _farm.Ground.CountCovers(job.Left, counts);
        if (!implements.CanWork(counts)) return null;
        return Pass = new FieldPass(job, vehicle, implements, PlanFor(job, implements.Settings), implements.WarningFor(counts), _farm.Ground);
    }

    /// <summary>Ends the pass, finished or not, and lets others have the field.</summary>
    internal void Release(long nowMs)
    {
        BringUpToDate(nowMs);
        var pass = Pass!;
        pass.Job.Cover(pass, _farm.World.WidthPx);
        Pass = null;
        if (pass.Job.Left.IsEmpty) _jobs.Remove(pass.Job);
        StartGrowth(nowMs);
        WakeWaiting();
    }

    /// <summary>Applies the work done by <paramref name="nowMs"/>. Working any of the field ends what grows there.</summary>
    internal void BringUpToDate(long nowMs)
    {
        if (Pass?.BringUpToDate(nowMs) != true || _growth is null) return;
        _growth = null;
        _farm.Events.Cancel(this);
    }

    /// <summary>The field has grown.</summary>
    void IEventHandler.Handle(long nowMs)
    {
        BringUpToDate(nowMs);
        if (_growth is null) return;
        _farm.Ground.Set(_cells, _growth.Becomes);
        _growth = null;
        StartGrowth(nowMs);
        WakeWaiting();
    }

    internal IEnumerable<long> StateToHash() =>
        new[] { Pixels.Field.Id.Value, GrownMs ?? -1, Pass?.Job.Id.Value ?? 0, Pass?.Vehicle.Value ?? 0, Pass?.StartMs ?? -1, Pass?.PiecesDone ?? -1 }
            .Concat(_jobs.SelectMany(j => j.StateToHash()));

    private void WakeWaiting() => _farm.WakeVehiclesWaitingFor(step => step is WorkField work && work.Field == Pixels.Field.Id);

    /// <summary>Growth starts once the whole field has the same cover.</summary>
    private void StartGrowth(long nowMs)
    {
        if (_growth is not null || _cells.Length == 0) return;
        var ground = _farm.Ground.Cells;
        var cover = ground[_cells[0]];
        if (_growthRules.FirstOrDefault(r => r.From == cover) is not { } rule) return;
        foreach (var cell in _cells)
            if (ground[cell] != cover) return;
        _growth = rule;
        _farm.Events.Schedule(nowMs + (long)Math.Ceiling(rule.Hours * 3_600_000), this);
    }

    private FieldPassPlan PlanFor(FieldJob job, PassSettings settings)
    {
        if (job.IsStarted) return Plan();
        if (!_wholePlans.TryGetValue(settings, out var whole)) _wholePlans[settings] = whole = Plan();
        return whole;

        FieldPassPlan Plan() => new(job.Left, WorkDirection.For(Pixels.Field), settings, _farm.World.MetresPerPixel, _farm.World.WidthPx);
    }
}
