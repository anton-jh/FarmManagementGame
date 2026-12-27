using FarmGame.Core.Ground;
using FarmGame.Core.Maps;

namespace FarmGame.Core.Simulation;

/// <summary>A field going round the prototype's cycle, with the steps planned for it.</summary>
public sealed class WorkedField : IEventHandler
{
    private readonly Queue<FieldStep> _steps = new();
    private readonly EventQueue _events;
    private readonly GroundLayer _ground;
    private readonly int[] _cells;
    private int _stepsDone;
    private int _nextPiece;

    internal WorkedField(FieldPixels pixels, EventQueue events, GroundLayer ground, GroundCover startCover)
    {
        Pixels = pixels;
        _events = events;
        _ground = ground;
        _cells = FieldCells.Of(pixels.Pixels, ground.WidthPx);
        ground.Set(_cells, startCover);
    }

    public FieldPixels Pixels { get; }

    /// <summary>The step under way, if any, and the planned ones, in time order.</summary>
    public IReadOnlyCollection<FieldStep> Steps => _steps;

    EventOrder IEventHandler.Order => new(EventPhase.FieldWork, Pixels.Field.Id.Value);

    public override string ToString() => Pixels.Field.Name;

    internal void Add(FieldStep step)
    {
        _steps.Enqueue(step);
        if (_steps.Count == 1) ScheduleNext(step);
    }

    /// <summary>
    /// Applies the pieces the vehicle has finished by <paramref name="nowMs"/>. The ground under work is behind until
    /// this is called, so anything that reads or changes a field's ground at a time of its own calls it first.
    /// </summary>
    internal void BringUpToDate(long nowMs)
    {
        if (!_steps.TryPeek(out var step) || step is not Job job) return;
        var done = job.Plan.PiecesDoneAt(nowMs - job.StartMs);
        if (done == _nextPiece) return;
        _ground.Set(job.Plan.Cells(_nextPiece, done), job.Leaves);
        _nextPiece = done;
    }

    /// <summary>The swath under way is finished, or the growth is over.</summary>
    void IEventHandler.Handle(long nowMs)
    {
        var step = _steps.Peek();
        switch (step)
        {
            case Job job:
                BringUpToDate(nowMs);
                if (_nextPiece < job.Plan.PieceCount)
                {
                    ScheduleNext(job);
                    return;
                }
                job.Vehicle.Finish(job);
                break;
            case Growth growth:
                _ground.Set(_cells, growth.Leaves);
                break;
            default:
                throw new InvalidOperationException($"Unknown step {step.GetType().Name}.");
        }
        _steps.Dequeue();
        _stepsDone++;
        _nextPiece = 0;
        if (_steps.TryPeek(out var next)) ScheduleNext(next);
    }

    private void ScheduleNext(FieldStep step) =>
        _events.Schedule(step is Job job ? job.StartMs + job.Plan.SwathEndMs(_nextPiece) : step.EndMs, this);

    /// <summary>Adds the progress at <paramref name="nowMs"/> to a hash of the simulation's state. Steps that haven't started aren't part of it.</summary>
    internal ulong AddToHash(ulong hash, long nowMs)
    {
        var current = _steps.TryPeek(out var step) && step.StartMs <= nowMs ? step : null;
        foreach (var value in (ReadOnlySpan<long>)
                 [Pixels.Field.Id.Value, _stepsDone, current?.StartMs ?? -1, current?.EndMs ?? -1, current is Job job ? job.Vehicle.Id.Value : 0, _nextPiece])
            hash = (hash ^ (ulong)value) * 1099511628211UL;
        return hash;
    }
}
