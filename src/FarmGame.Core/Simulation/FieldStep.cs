using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;

namespace FarmGame.Core.Simulation;

/// <summary>Something that happens to a field at a known time.</summary>
/// <param name="Leaves">What every pixel of the field is once the step is over.</param>
public abstract record FieldStep(long StartMs, long EndMs, GroundCover Leaves);

/// <summary>Growing: nothing changes until the end.</summary>
public sealed record Growth(long StartMs, long EndMs, GroundCover Becomes) : FieldStep(StartMs, EndMs, Becomes);

/// <summary>Jobs are numbered in the order they are planned.</summary>
public readonly record struct JobId(int Value);

/// <summary>A vehicle working a whole field once.</summary>
public sealed record Job(JobId Id, Vehicle Vehicle, WorkedField Field, FieldPassPlan Plan, long StartMs)
    : FieldStep(StartMs, StartMs + Plan.DurationMs, Vehicle.Implement.Leaves)
{
    /// <summary>How much of the field's area is worked at <paramref name="nowMs"/>, from 0 to 1.</summary>
    public double WorkedShareAt(long nowMs) => (double)Plan.Cells(0, Plan.PiecesDoneAt(nowMs - StartMs)).Length / Plan.AllCells.Length;

    /// <summary>The numbers and names only: a job, its vehicle and its field refer to each other.</summary>
    public override string ToString() => $"job {Id.Value}: {Vehicle.Name} on {Field.Pixels.Field.Name}";
}
