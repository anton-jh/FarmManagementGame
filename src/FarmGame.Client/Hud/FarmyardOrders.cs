using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>What a vehicle can be told to do at the farmyard.</summary>
public sealed class FarmyardOrders(SpotOrders orders)
{
    public IEnumerable<RingOption> Visit(OrderSpot at)
    {
        var vehicle = at.Vehicle;
        if (at is PlanSpot || vehicle.ParkedIn is null || vehicle.Steps.Count > 0)
            yield return new RingOption(RingPlace.Left, MenuIcon.Farmyard, "Go to farmyard", new OrderOption("Go to farmyard", () => GoTo(at), at.Timing));
        if (at.CanCarryGrain)
            yield return new RingOption(RingPlace.Right, MenuIcon.Empty, "Empty at farmyard",
                new OrderOption("Empty at farmyard", () => orders.Give(at, spot => new AddEmptyAtFarmyard(vehicle.Id) { At = spot.Place }), at.Timing));
    }

    public void GoTo(OrderSpot at) => orders.Give(at, spot => new AddDriveToFarmyard(at.Vehicle.Id) { At = spot.Place });

    public IEnumerable<RingOption> DetachAll(OrderSpot at)
    {
        if (at.Mounted.Items.Count > 0)
            yield return new RingOption(RingPlace.UpLeft, MenuIcon.Detach, "Detach all",
                new OrderOption("Detach all in farmyard", () => orders.Give(at, spot => CombinedOrders.DetachAll(at.Vehicle, spot.Place)), at.Timing));
    }
}
