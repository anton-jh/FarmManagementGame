using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>A place in a vehicle's queue where the player can add something.</summary>
public abstract record OrderSpot(Vehicle Vehicle)
{
    public abstract OrderTiming Timing { get; }

    public abstract QueuePlace Place { get; }

    /// <summary>What is attached there.</summary>
    public MountedImplements Mounted => Vehicle.MountedBefore(Place);

    public bool CanCarryGrain => Vehicle.Tank is not null || HasTrailer;

    public bool HasTrailer => Mounted.Items.Any(i => i.Implement.Tank is not null);
}

/// <summary>Where an order goes that is given outside the planning view.</summary>
/// <param name="Chosen">Null if that follows the keys.</param>
public sealed record DirectSpot(Vehicle Vehicle, OrderChain Chain, OrderTiming? Chosen = null) : OrderSpot(Vehicle)
{
    public override OrderTiming Timing => Chosen ?? OrderMark.ByKeys;

    public override QueuePlace Place => Timing switch
    {
        OrderTiming.Replace => QueuePlace.Instead,
        OrderTiming.First => Chain.PlaceOfNext(Vehicle),
        OrderTiming.Last => QueuePlace.End,
        _ => throw new InvalidOperationException($"{Timing} isn't for orders given outside the planning view."),
    };
}
