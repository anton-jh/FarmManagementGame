using FarmGame.Client.Orders;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>A place in a vehicle's queue where the player can add something.</summary>
public abstract record OrderSpot(Vehicle Vehicle)
{
    public abstract QueuePlace Place { get; }

    /// <summary>What is attached there.</summary>
    public abstract MountedImplements Mounted { get; }

    public bool CanCarryGrain => Vehicle.Tank is not null || HasTrailer;

    public bool HasTrailer => Mounted.Items.Any(i => i.Implement.Tank is not null);

    public OrderTiming Timing() => OrderMark.Of(Place);
}

/// <summary>Where a direct order goes: at once, or after the other direct ones while Shift is held.</summary>
public sealed record DirectSpot(Vehicle Vehicle) : OrderSpot(Vehicle)
{
    public override QueuePlace Place => PlayerOrders.DirectPlace;

    public override MountedImplements Mounted => Vehicle.MountedBefore(PlayerOrders.DirectPlace.AfterOthers ? Vehicle.DirectCount : 0);
}
