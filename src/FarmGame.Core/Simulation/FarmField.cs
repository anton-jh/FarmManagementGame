using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;

namespace FarmGame.Core.Simulation;

/// <summary>A field during a game: its jobs, and what grows on it. Its ground belongs to the pixels.</summary>
public sealed class FarmField : IEventHandler
{
    private readonly FarmSimulation _farm;
    private readonly FieldLines _lines;
    private readonly ValueList<GrowthRule> _growthRules;
    private readonly List<FieldJob> _jobs = [];
    private readonly List<FieldPass> _passes = [];
    private GrowthRule? _growth;

    internal FarmField(FarmSimulation farm, FieldPixels pixels, GroundCover startCover, ValueList<GrowthRule> growthRules)
    {
        _farm = farm;
        Pixels = pixels;
        _lines = new FieldLines(pixels.Pixels, WorkDirection.For(pixels.Field), farm.World.MetresPerPixel, farm.World.WidthPx);
        _growthRules = growthRules;
        _farm.Ground.Set(_lines.Cells, startCover);
        StartGrowth(0);
    }

    internal FarmField(FarmField other, FarmSimulation farm)
    {
        _farm = farm;
        Pixels = other.Pixels;
        _lines = other._lines;
        _growthRules = other._growthRules;
        _growth = other._growth;
        _jobs.AddRange(other._jobs.Select(j => new FieldJob(j, this)));
        _passes.AddRange(other._passes.Select(p => new FieldPass(p, _jobs[other._jobs.IndexOf(p.Job)], farm.Ground)));
        if (other.GrownMs is { } grownMs) _farm.Events.Schedule(grownMs, this);
    }

    public FieldPixels Pixels { get; }

    /// <summary>What is to be done on the field, one after the other. Only the first is worked on.</summary>
    public IReadOnlyList<FieldJob> Jobs => _jobs;

    /// <summary>The work under way, one for each vehicle, in the order they started. All of it is on the first job.</summary>
    public IReadOnlyList<FieldPass> Passes => _passes;

    internal int PixelCount => _lines.Cells.Length;

    internal double MetresPerPixel => _lines.MetresPerPixel;

    /// <summary>What the field is growing into, if it is.</summary>
    public GroundCover? GrowsInto => _growth?.Becomes;

    /// <summary>When the field has grown, if it is growing.</summary>
    public long? GrownMs => _farm.Events.NextMs(this);

    EventOrder IEventHandler.Order => new(EventPhase.Fields, Pixels.Field.Id.Value);

    public override string ToString() => Pixels.Field.Name;

    public FieldJob? Job(JobId id) => _jobs.Find(j => j.Id == id);

    internal void AddJob(JobId id) => _jobs.Add(new FieldJob(id, this, _lines));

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

    /// <summary>Takes a job away, whether or not it is done. Work under way ends when its vehicles are told.</summary>
    internal void RemoveJob(FieldJob job)
    {
        _jobs.Remove(job);
        WakeWaiting();
    }

    /// <summary>
    /// Claims a vehicle's first strip of a job, if the job is next and its implements can work all the ground there is to
    /// claim. Otherwise returns null and what the vehicle has to wait for.
    /// </summary>
    internal FieldPass? TryStart(FieldJob job, Vehicle vehicle, WorkingImplements implements, VehiclePose from, out WaitReason reason)
    {
        reason = WaitReason.OtherWorkFirst;
        if (_jobs[0] != job) return null;

        reason = WaitReason.GroundNotReady;
        Span<int> counts = stackalloc int[byte.MaxValue + 1];
        job.CountCovers(_farm.Ground, counts);
        if (!implements.CanWork(counts) || job.Claim(implements.Settings, from) is not { } strip) return null;
        var pass = new FieldPass(job, vehicle.Id, implements, implements.WarningFor(counts), strip, vehicle.FieldSpeedKmPerHour, _farm.Ground);
        _passes.Add(pass);
        return pass;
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
        foreach (var pass in _passes) isWorked |= pass.BringUpToDate(nowMs);
        if (!isWorked || _growth is null) return;
        _growth = null;
        _farm.Events.Cancel(this);
    }

    /// <summary>The field has grown.</summary>
    void IEventHandler.Handle(long nowMs)
    {
        BringUpToDate(nowMs);
        if (_growth is null) return;
        _farm.Ground.Set(_lines.Cells, _growth.Becomes);
        _growth = null;
        StartGrowth(nowMs);
        WakeWaiting();
    }

    internal IEnumerable<long> StateToHash() =>
        [Pixels.Field.Id.Value, GrownMs ?? -1, .. _jobs.SelectMany(j => j.StateToHash()), .. _passes.SelectMany(p => p.StateToHash())];

    private void WakeWaiting() => _farm.WakeVehiclesWaitingFor(step => step switch
    {
        WorkField work => work.Field == Pixels.Field.Id,
        WaitForJob wait => wait.Field == Pixels.Field.Id,
        _ => false,
    });

    /// <summary>Growth starts once the whole field has the same cover.</summary>
    private void StartGrowth(long nowMs)
    {
        if (_growth is not null || PixelCount == 0) return;
        var ground = _farm.Ground.Cells;
        var cover = ground[_lines.Cells[0]];
        if (_growthRules.FirstOrDefault(r => r.From == cover) is not { } rule) return;
        foreach (var cell in _lines.Cells)
            if (ground[cell] != cover) return;
        _growth = rule;
        _farm.Events.Schedule(nowMs + (long)Math.Ceiling(rule.Hours * 3_600_000), this);
    }
}
