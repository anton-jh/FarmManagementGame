using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;

namespace FarmGame.Core.Simulation;

/// <summary>Jobs are numbered in the order they are added, across all fields.</summary>
public readonly record struct JobId(int Value);

/// <summary>One pass over a whole field, and how far it is (07, Queue and jobs). It outlives the vehicles that work on it.</summary>
public sealed class FieldJob
{
    private readonly StripLedger _unclaimed;
    private int _finishedPixels;

    internal FieldJob(JobId id, FarmField field, FieldLines lines)
        : this(id, field, new StripLedger(lines))
    {
    }

    internal FieldJob(FieldJob other, FarmField field)
        : this(other.Id, field, new StripLedger(other._unclaimed)) => _finishedPixels = other._finishedPixels;

    private FieldJob(JobId id, FarmField field, StripLedger unclaimed) => (Id, Field, _unclaimed) = (id, field, unclaimed);

    public JobId Id { get; }

    public FarmField Field { get; }

    /// <summary>Whether a vehicle that comes now would find ground to work.</summary>
    public bool HasGroundToClaim => _unclaimed.PixelCount > 0;

    /// <summary>Whether any of it is done or claimed.</summary>
    public bool IsStarted => _unclaimed.PixelCount < Field.PixelCount;

    internal bool IsDone => _finishedPixels == Field.PixelCount;

    /// <summary>How much of the field the job has covered at <paramref name="nowMs"/>, from 0 to 1.</summary>
    public double WorkedShareAt(long nowMs)
    {
        var worked = _finishedPixels;
        foreach (var pass in Field.Passes)
            if (pass.Job == this) worked += pass.WorkedPixelsAt(nowMs);
        return (double)worked / Field.PixelCount;
    }

    internal Strip? Claim(PassSettings settings, VehiclePose from) => _unclaimed.Claim(settings, from);

    /// <summary>Takes over what a vehicle has done of a strip. The rest can be claimed again.</summary>
    internal void Close(Strip strip, int piecesDone)
    {
        _finishedPixels += strip.Cells(0, piecesDone).Length;
        _unclaimed.GiveBack(strip, piecesDone);
    }

    /// <summary>Counts how many of the pixels to claim have each cover, indexed by cover.</summary>
    internal void CountCovers(GroundLayer ground, Span<int> counts) => _unclaimed.CountCovers(ground, counts);

    internal IEnumerable<long> StateToHash() => [Id.Value, _finishedPixels, .. _unclaimed.StateToHash()];
}
