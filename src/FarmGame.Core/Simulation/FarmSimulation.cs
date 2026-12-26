using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.World;

namespace FarmGame.Core.Simulation;

/// <summary>
/// The prototype farm: some fields go round a fixed cycle of work and growth, the rest stand still. Time is whole
/// milliseconds. The state at a time doesn't depend on the steps taken to get there, because everything that happens
/// has an exact time and worked fields share no pixels.
/// </summary>
public sealed class FarmSimulation
{
    private readonly WorkedField[] _worked;

    public FarmSimulation(CheckedMap map, PrototypeConfig config)
    {
        World = map.ToWorld();
        Ground = new GroundLayer(World.WidthPx, World.HeightPx);

        var fields = map.Fields.Fields;
        var resting = config.Cycle.Select(s => s switch
        {
            WorkStep work => config.Implement(work.Implement).Leaves,
            GrowStep grow => grow.Becomes,
            _ => throw new ArgumentException($"Unknown step {s.GetType().Name}.", nameof(config)),
        }).ToArray();
        foreach (var field in fields)
            Ground.Set(FieldCells.Of(field.Pixels, World.WidthPx), resting[field.Field.Id.Value % resting.Length]);

        // The fields nearest the first farmyard are worked, each starting at a different work step.
        var yard = map.Definition.Roads().Node(map.Definition.Farmyards[0].Node).Position;
        var workSteps = Enumerable.Range(0, config.Cycle.Count).Where(i => config.Cycle[i] is WorkStep).ToArray();
        _worked = fields
            .Where(f => workSteps.Length > 0 && f.AreaHectares(World.MetresPerPixel) >= config.MinFieldHectares)
            .OrderBy(f => f.Pixels.DistanceTo(yard.X, yard.Y)).ThenBy(f => f.Field.Id.Value)
            .Take(config.WorkedFields)
            .Select((f, i) => new WorkedField(f, WorkDirection.For(f.Field), config, workSteps[i % workSteps.Length], Ground, World.MetresPerPixel))
            .ToArray();
        AdvanceTo(0);
    }

    public WorldMap World { get; }

    public GroundLayer Ground { get; }

    public long NowMs { get; private set; }

    public IReadOnlyList<WorkedField> WorkedFields => _worked;

    /// <summary>Runs the simulation up to and including <paramref name="ms"/>.</summary>
    public void AdvanceTo(long ms)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ms, NowMs);
        foreach (var field in _worked) field.AdvanceTo(ms);
        NowMs = ms;
    }

    /// <summary>A hash of the whole simulation state, for comparing runs.</summary>
    public ulong StateHash()
    {
        var hash = (Ground.StateHash() ^ (ulong)NowMs) * 1099511628211UL;
        foreach (var field in _worked) hash = field.AddToHash(hash);
        return hash;
    }
}
