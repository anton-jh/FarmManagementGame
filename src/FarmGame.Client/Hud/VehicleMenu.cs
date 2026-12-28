using FarmGame.Client.Orders;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>The menu that a right click on a vehicle opens, wherever it is shown. It gives direct orders. With Shift held, they come after the other direct ones.</summary>
public sealed partial class VehicleMenu(FarmSimulation simulation, PlayerOrders orders) : Control
{
    private const long HourMs = 3_600_000;

    private static readonly int[] WaitHours = [1, 4, 12];

    private static QueuePlace.Direct Place => Input.IsKeyPressed(Key.Shift) ? QueuePlace.AfterDirect : QueuePlace.Now;

    /// <param name="at">Where on the screen.</param>
    public void Open(Vehicle vehicle, Vector2 at) => HudMenu.Open(this, at, Items(vehicle).ToList());

    private IEnumerable<HudMenuItem> Items(Vehicle vehicle)
    {
        var id = vehicle.Id;
        if (IsHeldBack(vehicle)) yield return new HudMenuItem("Continue plan anyway", () => orders.Give(new ContinuePlan(id)));
        if (vehicle.ParkedIn is null) yield return new HudMenuItem("Go to farmyard", () => orders.Give(new AddDriveToFarmyard(id) { At = Place }));
        if (vehicle.CanCarryGrain) yield return new HudMenuItem("Empty at farmyard", () => orders.Give(new AddEmptyAtFarmyard(id) { At = Place }));
        if (vehicle.Mounted.Items.Count > 0) yield return new HudMenuItem("Detach all in farmyard", () => orders.Give(DirectOrders.DetachAll(vehicle, Place)));
        yield return new HudMenuItem("Free up", () => LosePlan(vehicle, $"Free up {vehicle.Name} and clear its plan?", "Free up", () => orders.Give(DirectOrders.FreeUp(vehicle))));
        foreach (var hours in WaitHours)
            yield return new HudMenuItem(hours == 1 ? "Wait 1 hour" : $"Wait {hours} hours", () => orders.Give(new AddWaitUntil(id, simulation.NowMs + hours * HourMs) { At = Place }));
        if (vehicle.StandsAt is not null && vehicle.Mounted.Items.Any(i => i.Implement.Tank is not null))
            yield return new HudMenuItem("Wait until the trailer is full or the harvest done", () => orders.Give(new AddWaitForTrailer(id) { At = Place }));
        if (vehicle.HasPlan) yield return new HudMenuItem("Clear plan", () => LosePlan(vehicle, $"Clear the plan of {vehicle.Name}?", "Clear plan", () => orders.Give(new ClearPlan(id))));
    }

    /// <summary>Whether its plan stops, or will, because direct orders have changed its implements.</summary>
    private bool IsHeldBack(Vehicle vehicle) => vehicle.Activity is Standing { Reason: WaitReason.ImplementsChanged }
        || (orders.IsForecastCurrent && orders.Forecast!.Of(vehicle.Id).Any(e => e.Reason == WaitReason.ImplementsChanged));

    /// <summary>Asks first if there is a plan to lose.</summary>
    private void LosePlan(Vehicle vehicle, string question, string confirm, Action act)
    {
        if (vehicle.HasPlan) HudDialog.Confirm(this, question, Enumerable.Range(vehicle.DirectCount, vehicle.Steps.Count - vehicle.DirectCount).Select(i => HudText.Name(vehicle, i, simulation)).ToList(), confirm, act);
        else act();
    }
}
