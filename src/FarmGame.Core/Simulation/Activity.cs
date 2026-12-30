using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Routing;

namespace FarmGame.Core.Simulation;

/// <summary>What a vehicle is doing right now.</summary>
/// <param name="Step">The step it is doing this for, or null if its queue is empty.</param>
/// <param name="Pass">Its part in the work on a field, from the moment it has claimed ground there.</param>
public abstract record Activity(long StartMs, VehicleStep? Step, FieldPass? Pass)
{
    internal abstract ActivityState ToState();
}

/// <summary>What keeps a vehicle from its step.</summary>
public enum WaitReason
{
    /// <summary>Another job on the field comes first, or has to finish the ground first if this one follows it.</summary>
    OtherWorkFirst,

    /// <summary>Its implements can't work the ground as it is, such as a crop that isn't ripe.</summary>
    GroundNotReady,

    /// <summary>Orders in front of its work have left it with other implements than that was planned with. The player has to put that right or tell it to go on.</summary>
    ImplementsChanged,

    /// <summary>It is to detach an implement where it stands, which is on a road. Only a change to its queue helps.</summary>
    OnRoad,

    /// <summary>It has nothing attached that is switched on. Only a change to its queue helps.</summary>
    NoImplement,

    /// <summary>Another vehicle has the implement or is just attaching it.</summary>
    ImplementInUse,

    /// <summary>What the implement was to be attached to isn't there. Only a change to its queue helps.</summary>
    NoMountingPoint,

    /// <summary>It is to wait until a time.</summary>
    NotTimeYet,

    /// <summary>It is to wait until a job is done.</summary>
    JobNotDone,

    /// <summary>On a field, something else is attached where the implement is to go. Only a change to its queue helps.</summary>
    MountingPointTaken,

    /// <summary>It is to wait until its trailer is full, and more grain is to come.</summary>
    TrailerNotFull,

    /// <summary>It has grain for a support vehicle, and there is one on its job. It keeps its strip if it has one.</summary>
    TrailerComing,

    /// <summary>It supports a job where nobody needs it yet.</summary>
    NothingToCollect,

    /// <summary>It supports a job and stands where a combine empties, or soon will.</summary>
    Collecting,

    /// <summary>Something stands in its strip. It keeps the strip.</summary>
    Blocked,

    /// <summary>It is in line for the bin site.</summary>
    NotItsTurn,

    /// <summary>The next grain it would cut doesn't fit into its tank, and there is no trailer for it. It keeps its strip.</summary>
    TankFull,
}

/// <summary>Standing still: waiting, or idle if it has no step.</summary>
/// <param name="Reason">Null only if it is idle.</param>
/// <param name="Pass">Set if it waits on the field to go on with its work.</param>
/// <param name="PlayerKnows">Whether the player has been alerted that it is blocked.</param>
public sealed record Standing(long StartMs, VehicleStep? Step, WaitReason? Reason, FieldPass? Pass = null, bool PlayerKnows = false) : Activity(StartMs, Step, Pass)
{
    /// <summary>Since when its grain waits for a trailer, or null if that isn't what it waits for. A new reason to wait for one doesn't change it.</summary>
    internal long? GrainWaitsSinceMs { get; init; }

    internal override ActivityState ToState() => new StandingState(StartMs, Reason, PlayerKnows, GrainWaitsSinceMs);
}

/// <summary>Driving somewhere without working.</summary>
/// <param name="Pass">The work it starts or goes on with when it arrives, or null if there is none.</param>
/// <param name="ToTrailer">The trailer it empties its tank into first, if it drives to one.</param>
public sealed record Driving(long StartMs, VehicleStep? Step, Route Route, FieldPass? Pass, ImplementId? ToTrailer = null) : Activity(StartMs, Step, Pass)
{
    public long EndMs => StartMs + Route.DurationMs;

    internal override ActivityState ToState() => new DrivingState(StartMs, Route.ToState(), ToTrailer);
}

/// <summary>In line for the bin site: standing, or moving up on the road. Its place is told in metres of road that are left.</summary>
public sealed record InLine : Activity
{
    internal InLine(long startMs, VehicleStep step, Approach approach, double fromMetres, double toMetres, long movesMs, double speedKmPerHour)
        : base(startMs, step, null) =>
        (Approach, FromMetres, ToMetres, MovesMs, SpeedKmPerHour) = (approach, fromMetres, toMetres, movesMs, speedKmPerHour);

    internal Approach Approach { get; }

    /// <summary>Where it was when it last started to move.</summary>
    internal double FromMetres { get; init; }

    /// <summary>Where it stops.</summary>
    internal double ToMetres { get; init; }

    /// <summary>When it last started to move.</summary>
    internal long MovesMs { get; init; }

    internal double SpeedKmPerHour { get; }

    /// <summary>Whether it waits at the bin site itself, because it was in the farmyard already.</summary>
    internal bool IsAtBinSite => FromMetres == 0;

    /// <summary>When it stops.</summary>
    internal long ArrivesMs => MovesMs + (long)Math.Ceiling((FromMetres - ToMetres) * 3600 / SpeedKmPerHour);

    /// <summary>How much road is left.</summary>
    internal double LeftAt(long nowMs) => nowMs >= ArrivesMs ? ToMetres : Math.Max(ToMetres, FromMetres - (nowMs - MovesMs) * SpeedKmPerHour / 3600);

    internal override ActivityState ToState() => new InLineState(StartMs, FromMetres, ToMetres, MovesMs, SpeedKmPerHour);
}

/// <summary>Working on a job, one strip after another.</summary>
public sealed record Working(long StartMs, VehicleStep Step, FieldPass Pass) : Activity(StartMs, Step, Pass)
{
    internal override ActivityState ToState() => new WorkingState(StartMs);
}

/// <summary>Standing while an implement is attached or detached. The change is made at the end.</summary>
/// <param name="Step">An <see cref="AttachImplement"/>, a <see cref="DetachImplement"/>, a <see cref="DetachInPlace"/> or a <see cref="LeaveImplement"/>.</param>
public sealed record ChangingImplement(long StartMs, VehicleStep Step, long EndMs) : Activity(StartMs, Step, null)
{
    internal override ActivityState ToState() => new ChangingImplementState(StartMs, EndMs);
}

/// <summary>Standing while its grain runs out.</summary>
/// <param name="Pass">The work it goes on with after that, if there is any.</param>
/// <param name="From">The trailer it empties, or null for its own tank.</param>
/// <param name="Into">The trailer it empties into, or null for the farmyard's bin site.</param>
public sealed record Emptying(long StartMs, VehicleStep Step, GrainTransfer Transfer, FieldPass? Pass, ImplementId? From, ImplementId? Into) : Activity(StartMs, Step, Pass)
{
    internal override ActivityState ToState() => new EmptyingState(StartMs, Transfer.ToState(), From, Into);
}
