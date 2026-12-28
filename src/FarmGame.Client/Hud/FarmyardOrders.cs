using FarmGame.Client.Orders;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>What a vehicle can be told to do at the farmyard, now or in its plan.</summary>
public sealed class FarmyardOrders(PlayerOrders orders)
{
    public IEnumerable<HudMenuItem> Visit(OrderSpot at)
    {
        var vehicle = at.Vehicle;
        if (at is PlanSpot || vehicle.ParkedIn is null) yield return new HudMenuItem("Go to farmyard", () => orders.Give(new AddDriveToFarmyard(vehicle.Id) { At = at.Place }), at.Timing);
        if (at.CanCarryGrain) yield return new HudMenuItem("Empty at farmyard", () => orders.Give(new AddEmptyAtFarmyard(vehicle.Id) { At = at.Place }), at.Timing);
    }

    public IEnumerable<HudMenuItem> DetachAll(OrderSpot at)
    {
        if (at.Mounted.Items.Count > 0) yield return new HudMenuItem("Detach all in farmyard", () => orders.Give(CombinedOrders.DetachAll(at.Vehicle, at.Place)), at.Timing);
    }
}
