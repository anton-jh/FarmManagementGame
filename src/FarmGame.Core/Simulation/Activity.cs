using FarmGame.Core.Grain;
using FarmGame.Core.Routing;

namespace FarmGame.Core.Simulation;

/// <summary>What a vehicle is doing right now.</summary>
/// <param name="Step">The step it is doing this for, or null if its queue is empty.</param>
/// <param name="Pass">Its part in the work on a field, from the moment it has claimed ground there.</param>
public abstract record Activity(long StartMs, VehicleStep? Step, FieldPass? Pass);

/// <summary>What keeps a vehicle from its step.</summary>
public enum WaitReason
{
    /// <summary>Another job on the field comes first, or has to finish the ground first if this one follows it.</summary>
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

    /// <summary>The next grain it would cut doesn't fit into its tank. It keeps its strip.</summary>
    TankFull,
}

/// <summary>Standing still: waiting, or idle if it has no step.</summary>
/// <param name="Reason">Null only if it is idle.</param>
/// <param name="Pass">Set if it waits on the field to go on with its work.</param>
public sealed record Standing(long StartMs, VehicleStep? Step, WaitReason? Reason, FieldPass? Pass = null) : Activity(StartMs, Step, Pass);

/// <summary>Driving somewhere without working.</summary>
/// <param name="Pass">The work it starts when it arrives, or null if it only drives.</param>
public sealed record Driving(long StartMs, VehicleStep? Step, Route Route, FieldPass? Pass) : Activity(StartMs, Step, Pass)
{
    public long EndMs => StartMs + Route.DurationMs;
}

/// <summary>Working on a job, one strip after another.</summary>
public sealed record Working(long StartMs, VehicleStep Step, FieldPass Pass) : Activity(StartMs, Step, Pass);

/// <summary>Standing at the farmyard's bin site while its grain runs out.</summary>
public sealed record Emptying(long StartMs, VehicleStep Step, GrainTransfer Transfer) : Activity(StartMs, Step, null);
