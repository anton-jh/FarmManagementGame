using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Core.Simulation;

/// <summary>A field during a game: who works it, and what grows on it. Its ground belongs to the pixels.</summary>
public sealed class FarmField : IEventHandler
{
    private readonly FarmSimulation _farm;
    private readonly int[] _cells;
    private readonly ValueList<GrowthRule> _growthRules;

    /// <summary>The passes over the whole field so far, by implement. They never change, so copies share them.</summary>
    private readonly Dictionary<ImplementId, FieldPassPlan> _wholePasses;
    private GrowthRule? _growth;

    internal FarmField(FarmSimulation farm, FieldPixels pixels, GroundCover startCover, ValueList<GrowthRule> growthRules)
    {
        _farm = farm;
        Pixels = pixels;
        _cells = FieldCells.Of(pixels.Pixels, farm.World.WidthPx);
        _growthRules = growthRules;
        _wholePasses = [];
        _farm.Ground.Set(_cells, startCover);
        StartGrowth(0);
    }

    internal FarmField(FarmField other, FarmSimulation farm)
    {
        _farm = farm;
        Pixels = other.Pixels;
        _cells = other._cells;
        _growthRules = other._growthRules;
        _wholePasses = new Dictionary<ImplementId, FieldPassPlan>(other._wholePasses);
        _growth = other._growth;
        if (other.Job is { } job) Job = new FieldJob(job, this, farm.Ground);
        if (other.GrownMs is { } grownMs) _farm.Events.Schedule(grownMs, this);
    }

    public FieldPixels Pixels { get; }

    /// <summary>The job of the vehicle that works the field or is on its way to, if any. There is one at a time.</summary>
    public FieldJob? Job { get; private set; }

    /// <summary>What the field is growing into, if it is.</summary>
    public GroundCover? GrowsInto => _growth?.Becomes;

    /// <summary>When the field has grown, if it is growing.</summary>
    public long? GrownMs => _farm.Events.NextMs(this);

    EventOrder IEventHandler.Order => new(EventPhase.Fields, Pixels.Field.Id.Value);

    public override string ToString() => Pixels.Field.Name;

    /// <summary>Reserves the field for a vehicle if it is free and has ground the implement can work.</summary>
    internal FieldJob? TryClaim(VehicleId vehicle, Implement implement)
    {
        if (Job is not null) return null;
        var left = GroundFor(implement);
        if (left.IsEmpty) return null;
        return Job = new FieldJob(this, vehicle, implement, PassOver(left, implement), _farm.Ground);
    }

    /// <summary>Ends the job, finished or not, and lets others have the field.</summary>
    internal void Release(long nowMs)
    {
        Job!.BringUpToDate(nowMs);
        Job = null;
        StartGrowth(nowMs);
        WakeWaiting();
    }

    /// <summary>The field has grown.</summary>
    void IEventHandler.Handle(long nowMs)
    {
        _farm.Ground.Set(_cells, _growth!.Becomes);
        _growth = null;
        StartGrowth(nowMs);
        WakeWaiting();
    }

    private void WakeWaiting() => _farm.WakeVehiclesWaitingFor(step => step is WorkField work && work.Field == Pixels.Field.Id);

    internal IEnumerable<long> StateToHash() =>
        [Pixels.Field.Id.Value, GrownMs ?? -1, Job?.Vehicle.Value ?? 0, Job?.StartMs ?? -1, Job?.PiecesDone ?? -1];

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

    private PixelSpans GroundFor(Implement implement)
    {
        var pixels = Pixels.Pixels;
        var ground = _farm.Ground;
        Span<bool> canWork = stackalloc bool[byte.MaxValue + 1];
        foreach (var cover in implement.WorksOn) canWork[(int)cover] = true;
        var builder = new PixelSpans.Builder(pixels.Top);
        var runs = new List<int>();
        for (var y = pixels.Top; y < pixels.Bottom; y++)
        {
            runs.Clear();
            var row = pixels.Row(y);
            for (var i = 0; i < row.Length; i += 2)
            {
                var isInRun = false;
                for (var x = row[i]; x < row[i + 1]; x++)
                {
                    if (canWork[(int)ground[x, y]] == isInRun) continue;
                    runs.Add(x);
                    isInRun = !isInRun;
                }
                if (isInRun) runs.Add(row[i + 1]);
            }
            builder.AddRow(y, runs);
        }
        return builder.Build();
    }

    private FieldPassPlan PassOver(PixelSpans ground, Implement implement)
    {
        if (ground.PixelCount < Pixels.Pixels.PixelCount) return Plan();
        if (!_wholePasses.TryGetValue(implement.Id, out var whole)) _wholePasses[implement.Id] = whole = Plan();
        return whole;

        FieldPassPlan Plan() => new(ground, WorkDirection.For(Pixels.Field), implement, _farm.World.MetresPerPixel, _farm.World.WidthPx);
    }
}
