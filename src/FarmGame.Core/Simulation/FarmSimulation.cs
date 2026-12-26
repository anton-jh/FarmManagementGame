using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.World;

namespace FarmGame.Core.Simulation;

/// <summary>
/// The prototype farm: some fields go round a fixed cycle of work and growth, the rest stand still. Time is whole
/// milliseconds. The state at a time doesn't depend on the steps taken to get there, because everything that happens
/// has an exact time and worked fields share no pixels.
/// </summary>
public sealed class FarmSimulation
{
    private const double MachineSpacingMetres = 14;

    private readonly WorkedField[] _worked;
    private readonly Dictionary<FieldId, WorkedField> _workedById;
    private readonly Machine[] _machines;
    private readonly WorkPlanner _planner;
    private readonly DateTime _start;

    public FarmSimulation(CheckedMap map, PrototypeConfig config)
    {
        World = map.ToWorld();
        Ground = new GroundLayer(World.WidthPx, World.HeightPx);
        _start = config.StartDate.ToDateTime(TimeOnly.MinValue);
        PlanAheadMs = config.PlanAheadDays * 86_400_000L;

        var fields = map.Fields.Fields;
        foreach (var field in fields)
            Ground.Set(FieldCells.Of(field.Pixels, World.WidthPx), CoverAfter(config, field.Field.Id.Value % config.Cycle.Count));

        // The machines start in a row at the first farmyard.
        var yard = map.Definition.Roads().Node(map.Definition.Farmyards[0].Node).Position;
        _machines = config.Machines
            .Select((m, i) => new Machine(new MachineId(i + 1), m.Name, config.Implement(m.Implement),
                new MachinePose(yard.X + i * MachineSpacingMetres / World.MetresPerPixel, yard.Y, 0, -1, false)))
            .ToArray();
        _planner = new WorkPlanner(config, _machines);

        // The fields nearest the farmyard are worked, each starting at a different work step.
        var workSteps = Enumerable.Range(0, config.Cycle.Count).Where(i => config.Cycle[i] is WorkStep).ToArray();
        var worked = fields
            .Where(f => workSteps.Length > 0 && f.AreaHectares(World.MetresPerPixel) >= config.MinFieldHectares)
            .OrderBy(f => f.Pixels.DistanceTo(yard.X, yard.Y)).ThenBy(f => f.Field.Id.Value)
            .Take(config.WorkedFields)
            .ToArray();
        _worked = new WorkedField[worked.Length];
        for (var i = 0; i < worked.Length; i++)
        {
            var firstStep = workSteps[i % workSteps.Length];
            _worked[i] = new WorkedField(worked[i], Ground, CoverAfter(config, (firstStep + config.Cycle.Count - 1) % config.Cycle.Count));
            var direction = WorkDirection.For(worked[i].Field);
            var passes = config.Cycle.OfType<WorkStep>().Select(s => s.Implement).Distinct()
                .ToDictionary(id => id, id => new FieldPassPlan(worked[i].Pixels, direction, config.Implement(id), World.MetresPerPixel, World.WidthPx));
            _planner.Add(_worked[i], passes, firstStep);
        }
        _workedById = _worked.ToDictionary(f => f.Pixels.Field.Id);
        AdvanceTo(0);
    }

    public WorldMap World { get; }

    public GroundLayer Ground { get; }

    public long NowMs { get; private set; }

    public IReadOnlyList<WorkedField> WorkedFields => _worked;

    public IReadOnlyList<Machine> Machines => _machines;

    /// <summary>How far ahead work is planned.</summary>
    public long PlanAheadMs { get; }

    /// <summary>The field's planned steps, or null if it isn't worked.</summary>
    public WorkedField? Worked(FieldId field) => _workedById.GetValueOrDefault(field);

    /// <summary>The calendar's date and time at a simulation time.</summary>
    public DateTime DateAt(long ms) => _start.AddTicks(ms * TimeSpan.TicksPerMillisecond);

    /// <summary>Runs the simulation up to and including <paramref name="ms"/>.</summary>
    public void AdvanceTo(long ms)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(ms, NowMs);
        _planner.PlanUntil(ms + PlanAheadMs);
        foreach (var field in _worked) field.AdvanceTo(ms);
        foreach (var machine in _machines) machine.AdvanceTo(ms);
        NowMs = ms;
    }

    /// <summary>A hash of the whole simulation state, for comparing runs. Work that hasn't started isn't part of it.</summary>
    public ulong StateHash()
    {
        var hash = (Ground.StateHash() ^ (ulong)NowMs) * 1099511628211UL;
        foreach (var field in _worked) hash = field.AddToHash(hash, NowMs);
        return hash;
    }

    /// <summary>What a field looks like after a step of the cycle.</summary>
    private static GroundCover CoverAfter(PrototypeConfig config, int step) => config.Cycle[step] switch
    {
        WorkStep work => config.Implement(work.Implement).Leaves,
        GrowStep grow => grow.Becomes,
        var other => throw new ArgumentException($"Unknown step {other.GetType().Name}.", nameof(config)),
    };
}
