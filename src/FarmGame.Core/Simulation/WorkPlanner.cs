using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

/// <summary>
/// Plans the prototype's work ahead: each field's next step starts as soon as the field is ready, and work goes to
/// the matching machine that is free first. Stands in for the player's decisions. Fields are taken in the order they
/// become ready, so planning further ahead only adds to the plan and never changes it.
/// </summary>
internal sealed class WorkPlanner : IEventHandler
{
    private sealed class FieldRound(WorkedField field, IReadOnlyDictionary<ImplementId, FieldPassPlan> passes, int nextStep)
    {
        public WorkedField Field { get; } = field;
        public IReadOnlyDictionary<ImplementId, FieldPassPlan> Passes { get; } = passes;
        public int NextStep { get; set; } = nextStep;
    }

    private readonly EventQueue _events;
    private readonly PrototypeConfig _config;
    private readonly IReadOnlyList<Machine> _machines;

    /// <summary>Fields by when they are ready; those ready together go in field ID order.</summary>
    private readonly PriorityQueue<FieldRound, (long ReadyMs, int FieldId)> _ready = new();
    private readonly long _planAheadMs;
    private int _jobsPlanned;

    public WorkPlanner(EventQueue events, PrototypeConfig config, long planAheadMs, IReadOnlyList<Machine> machines)
    {
        _events = events;
        _planAheadMs = planAheadMs;
        _config = config;
        _machines = machines;
    }

    public void Add(WorkedField field, IReadOnlyDictionary<ImplementId, FieldPassPlan> passes, int firstStep) =>
        _ready.Enqueue(new FieldRound(field, passes, firstStep), (0, field.Pixels.Field.Id.Value));

    EventOrder IEventHandler.Order => new(EventPhase.Planning, 0);

    public override string ToString() => "the work planner";

    /// <summary>Starts planning. Called once, after every field is added.</summary>
    public void Start() => _events.Schedule(_events.NowMs, this);

    /// <summary>Plans every step whose field is ready within the time planned ahead, and comes back when the next one is.</summary>
    void IEventHandler.Handle(long nowMs)
    {
        while (_ready.TryPeek(out var round, out var key))
        {
            if (key.ReadyMs > nowMs + _planAheadMs)
            {
                _events.Schedule(key.ReadyMs - _planAheadMs, this);
                return;
            }
            _ready.Dequeue();
            var step = Plan(round, _config.Cycle[round.NextStep], key.ReadyMs);
            round.Field.Add(step);
            round.NextStep = (round.NextStep + 1) % _config.Cycle.Count;
            _ready.Enqueue(round, (step.EndMs, key.FieldId));
        }
    }

    private FieldStep Plan(FieldRound round, CycleStep step, long readyMs)
    {
        switch (step)
        {
            case GrowStep grow:
                return new Growth(readyMs, readyMs + (long)Math.Ceiling(grow.Hours * 3_600_000), grow.Becomes);
            case WorkStep work:
                var machine = _machines.Where(m => m.Implement.Id == work.Implement).MinBy(m => (m.FreeFromMs, m.Id))!;
                var job = new Job(new JobId(++_jobsPlanned), machine, round.Field, round.Passes[work.Implement], Math.Max(readyMs, machine.FreeFromMs));
                machine.Add(job);
                return job;
            default:
                throw new InvalidOperationException($"Unknown step {step.GetType().Name}.");
        }
    }
}
