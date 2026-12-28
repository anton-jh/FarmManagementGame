using FarmGame.Core.Routing;

namespace FarmGame.Core.Simulation;

/// <summary>What a vehicle is doing right now.</summary>
/// <param name="Step">The step it is doing this for, or null if its queue is empty.</param>
public abstract record Activity(long StartMs, VehicleStep? Step);

/// <summary>What keeps a vehicle from its step.</summary>
public enum WaitReason
{
    /// <summary>Another job on the field comes first.</summary>
    OtherWorkFirst,

    /// <summary>Its implements can't work the ground as it is, such as a crop that isn't ripe.</summary>
    GroundNotReady,

    /// <summary>It has nothing attached that is switched on. Only a change to its queue helps.</summary>
    NoImplement,

    /// <summary>The implement is attached to another vehicle.</summary>
    ImplementInUse,

    /// <summary>What the implement was to be attached to isn't there. Only a change to its queue helps.</summary>
    NoMountingPoint,

    /// <summary>It is to wait until a time.</summary>
    NotTimeYet,

    /// <summary>It is to wait until a job is done.</summary>
    JobNotDone,
}

/// <summary>Standing still: waiting, or idle if it has no step.</summary>
/// <param name="Reason">Null only if it is idle.</param>
public sealed record Standing(long StartMs, VehicleStep? Step, WaitReason? Reason) : Activity(StartMs, Step);

/// <summary>Driving somewhere without working.</summary>
/// <param name="Pass">The work it starts when it arrives, or null if it only drives.</param>
public sealed record Driving(long StartMs, VehicleStep? Step, Route Route, FieldPass? Pass) : Activity(StartMs, Step)
{
    public long EndMs => StartMs + Route.DurationMs;
}

/// <summary>Working on a job, one strip after another.</summary>
public sealed record Working(long StartMs, VehicleStep Step, FieldPass Pass) : Activity(StartMs, Step);
