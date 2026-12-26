using FarmGame.Core.Ground;
using FarmGame.Core.Maps;

namespace FarmGame.Core.Simulation;

/// <summary>A field going round the prototype's cycle, with the steps planned for it.</summary>
public sealed class WorkedField
{
    private readonly Queue<FieldStep> _steps = new();
    private readonly GroundLayer _ground;
    private readonly int[] _cells;
    private int _stepsDone;
    private int _nextPiece;

    internal WorkedField(FieldPixels pixels, GroundLayer ground, GroundCover startCover)
    {
        Pixels = pixels;
        _ground = ground;
        _cells = FieldCells.Of(pixels.Pixels, ground.WidthPx);
        ground.Set(_cells, startCover);
    }

    public FieldPixels Pixels { get; }

    /// <summary>The step under way, if any, and the planned ones, in time order.</summary>
    public IReadOnlyCollection<FieldStep> Steps => _steps;

    internal void Add(FieldStep step) => _steps.Enqueue(step);

    /// <summary>Applies everything that happens up to and including <paramref name="nowMs"/>, in time order.</summary>
    internal void AdvanceTo(long nowMs)
    {
        while (_steps.TryPeek(out var step) && step.StartMs <= nowMs)
        {
            switch (step)
            {
                case Job job:
                    var done = job.Plan.PiecesDoneAt(nowMs - job.StartMs);
                    if (done > _nextPiece) _ground.Set(job.Plan.Cells(_nextPiece, done), job.Leaves);
                    _nextPiece = done;
                    break;
                case Growth growth:
                    if (growth.EndMs <= nowMs) _ground.Set(_cells, growth.Leaves);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown step {step.GetType().Name}.");
            }
            if (step.EndMs > nowMs) return;
            _steps.Dequeue();
            _stepsDone++;
            _nextPiece = 0;
        }
    }

    /// <summary>Adds the progress at <paramref name="nowMs"/> to a hash of the simulation's state. Steps that haven't started aren't part of it.</summary>
    internal ulong AddToHash(ulong hash, long nowMs)
    {
        var current = _steps.TryPeek(out var step) && step.StartMs <= nowMs ? step : null;
        foreach (var value in (ReadOnlySpan<long>)
                 [Pixels.Field.Id.Value, _stepsDone, current?.StartMs ?? -1, current?.EndMs ?? -1, current is Job job ? job.Machine.Id.Value : 0, _nextPiece])
            hash = (hash ^ (ulong)value) * 1099511628211UL;
        return hash;
    }
}
