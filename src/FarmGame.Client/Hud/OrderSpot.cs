using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>A place in a vehicle's queue where the player can add something.</summary>
public abstract record OrderSpot(Vehicle Vehicle, OrderTiming Timing)
{
    public abstract QueuePlace Place { get; }

    /// <summary>What is attached there.</summary>
    public MountedImplements Mounted => Vehicle.MountedBefore(Place);

    public bool CanCarryGrain => Vehicle.Tank is not null || Mounted.Items.Any(i => i.Implement.Tank is not null);
}

/// <summary>Where an order goes that is given outside the planning view.</summary>
public sealed record DirectSpot(Vehicle Vehicle, OrderTiming Timing, OrderChain Chain) : OrderSpot(Vehicle, Timing)
{
    public override QueuePlace Place => Timing switch
    {
        OrderTiming.Replace => QueuePlace.Instead,
        OrderTiming.First => Chain.PlaceOfNext(Vehicle),
        OrderTiming.Last => QueuePlace.End,
        _ => throw new InvalidOperationException($"{Timing} isn't for orders given outside the planning view."),
    };
}
