using FarmGame.Core.Routing;

namespace FarmGame.Core.Simulation;

/// <summary>What a vehicle is doing right now.</summary>
/// <param name="Step">The step it is doing this for, or null if its queue is empty.</param>
public abstract record Activity(long StartMs, VehicleStep? Step);

/// <summary>What keeps a vehicle from its step.</summary>
public enum WaitReason
{
    /// <summary>The field has no ground for its implement, or another vehicle works there.</summary>
    FieldNotReady,

    /// <summary>It has no implement of the kind the work asks for. Only a change to its queue helps.</summary>
    WrongImplement,

    /// <summary>The implement is attached to another vehicle.</summary>
    ImplementInUse,
}

/// <summary>Standing still: waiting, or idle if it has no step.</summary>
/// <param name="Reason">Null only if it is idle.</param>
public sealed record Standing(long StartMs, VehicleStep? Step, WaitReason? Reason) : Activity(StartMs, Step);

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
