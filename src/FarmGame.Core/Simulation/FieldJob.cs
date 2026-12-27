using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Core.Simulation;

/// <summary>Jobs are numbered in the order they are added, across all fields.</summary>
public readonly record struct JobId(int Value);

/// <summary>One pass over a whole field, and how far it is (07, Queue and jobs). It outlives the vehicles that work on it.</summary>
public sealed class FieldJob
{
    internal FieldJob(JobId id, FarmField field)
    {
        Id = id;
        Field = field;
        Left = field.Pixels.Pixels;
    }

    internal FieldJob(FieldJob other, FarmField field)
        : this(other.Id, field) => Left = other.Left;

    public JobId Id { get; }

    public FarmField Field { get; }

    /// <summary>The ground still to be worked, not counting what the pass under way has done.</summary>
    internal PixelSpans Left { get; private set; }

    /// <summary>The pass under way, if any.</summary>
    public FieldPass? Pass => Field.Pass is { } pass && pass.Job == this ? pass : null;

    /// <summary>Whether any of it is done or a vehicle is on its way to it.</summary>
    public bool IsStarted => Pass is not null || Left.PixelCount < Field.Pixels.Pixels.PixelCount;

    /// <summary>How much of the field the job has covered at <paramref name="nowMs"/>, from 0 to 1.</summary>
    public double WorkedShareAt(long nowMs) => 1 - (double)(Left.PixelCount - (Pass?.WorkedPixelsAt(nowMs) ?? 0)) / Field.Pixels.Pixels.PixelCount;

    /// <summary>Takes over what a pass has done when it ends.</summary>
    internal void Cover(FieldPass pass, int mapWidthPx)
    {
        if (pass.PiecesDone > 0) Left = pass.IsDone ? PixelSpans.Empty : Left.Without(pass.WorkedCells, mapWidthPx);
    }

    internal IEnumerable<long> StateToHash()
    {
        yield return Id.Value;
        yield return Left.PixelCount;
        if (Left.PixelCount == Field.Pixels.Pixels.PixelCount) yield break;
        for (var y = Left.Top; y < Left.Bottom; y++)
            foreach (var x in Left.Row(y).ToArray()) yield return ((long)y << 32) | (uint)x;
    }
}
