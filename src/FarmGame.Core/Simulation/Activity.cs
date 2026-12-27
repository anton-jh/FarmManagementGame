using FarmGame.Core.Routing;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Simulation;

/// <summary>What a vehicle is doing right now.</summary>
/// <param name="Step">The step it is doing this for, or null if its queue is empty.</param>
public abstract record Activity(long StartMs, VehicleStep? Step);

/// <summary>Standing still: waiting for a field to be ready, or idle if it has no step.</summary>
public sealed record Standing(long StartMs, VehicleStep? Step) : Activity(StartMs, Step)
{
    public FieldId? WaitsFor => (Step as WorkField)?.Field;
}

/// <summary>Driving somewhere without working.</summary>
/// <param name="Job">The work it starts when it arrives, or null if it only drives.</param>
public sealed record Driving(long StartMs, VehicleStep? Step, Route Route, FieldJob? Job) : Activity(StartMs, Step)
{
    public long EndMs => StartMs + Route.DurationMs;
}

public sealed record Working(long StartMs, VehicleStep Step, FieldJob Job) : Activity(StartMs, Step)
{
    public long EndMs => StartMs + Job.Plan.DurationMs;
}
