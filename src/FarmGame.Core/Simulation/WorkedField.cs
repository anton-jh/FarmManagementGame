using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;

namespace FarmGame.Core.Simulation;

/// <summary>A field going round the prototype's cycle, with the machine that works it.</summary>
public sealed class WorkedField
{
    private abstract record Step(GroundCover Leaves);
    private sealed record Work(Implement Implement, FieldPassPlan Plan) : Step(Implement.Leaves);
    private sealed record Grow(long DurationMs, GroundCover Becomes) : Step(Becomes);

    private readonly Step[] _steps;
    private readonly GroundLayer _ground;
    private readonly int[] _cells;
    private int _step;
    private long _stepStartMs;
    private int _nextPiece;
    private FieldPassPlan? _lastPlan;

    internal WorkedField(FieldPixels field, WorkDirection direction, PrototypeConfig config, int firstStep, GroundLayer ground, double metresPerPixel)
    {
        Field = field;
        _ground = ground;
        var plans = config.Cycle.OfType<WorkStep>().Select(s => s.Implement).Distinct()
            .ToDictionary(id => id, id => new FieldPassPlan(field.Pixels, direction, config.Implement(id), metresPerPixel, ground.WidthPx));
        _steps = config.Cycle.Select(Step (s) => s switch
        {
            WorkStep work => new Work(config.Implement(work.Implement), plans[work.Implement]),
            GrowStep grow => new Grow((long)Math.Ceiling(grow.Hours * 3_600_000), grow.Becomes),
            _ => throw new ArgumentException($"Unknown step {s.GetType().Name}.", nameof(config)),
        }).ToArray();
        _cells = FieldCells.Of(field.Pixels, ground.WidthPx);
        _step = firstStep;
        ground.Set(_cells, _steps[(firstStep + _steps.Length - 1) % _steps.Length].Leaves);
    }

    public FieldPixels Field { get; }

    /// <summary>The implement working the field, or the last one that did; null if none has yet.</summary>
    public Implement? Implement { get; private set; }

    /// <summary>Where the machine is at <paramref name="nowMs"/>, the simulation's current time. Null before any machine has come.</summary>
    public MachinePose? PoseAt(long nowMs)
    {
        if (_steps[_step] is Work work) return work.Plan.PoseAt(nowMs - _stepStartMs);
        return _lastPlan?.PoseAt(_lastPlan.DurationMs);
    }

    /// <summary>Applies everything that happens up to and including <paramref name="nowMs"/>, in time order.</summary>
    internal void AdvanceTo(long nowMs)
    {
        while (true)
        {
            var elapsed = nowMs - _stepStartMs;
            long duration;
            switch (_steps[_step])
            {
                case Work work:
                    Implement = work.Implement;
                    _lastPlan = work.Plan;
                    duration = work.Plan.DurationMs;
                    var first = _nextPiece;
                    while (_nextPiece < work.Plan.PieceCount && work.Plan.PieceEndMs(_nextPiece) <= elapsed) _nextPiece++;
                    if (_nextPiece > first) _ground.Set(work.Plan.Cells(first, _nextPiece), work.Leaves);
                    break;
                case Grow grow:
                    duration = grow.DurationMs;
                    if (duration <= elapsed) _ground.Set(_cells, grow.Leaves);
                    break;
                default:
                    throw new InvalidOperationException("Unknown step.");
            }
            if (duration > elapsed) return;
            _stepStartMs += duration;
            _step = (_step + 1) % _steps.Length;
            _nextPiece = 0;
        }
    }

    /// <summary>Adds the progress to a hash of the simulation's state.</summary>
    internal ulong AddToHash(ulong hash)
    {
        foreach (var value in (ReadOnlySpan<long>)[Field.Field.Id.Value, _step, _stepStartMs, _nextPiece])
            hash = (hash ^ (ulong)value) * 1099511628211UL;
        return hash;
    }
}
