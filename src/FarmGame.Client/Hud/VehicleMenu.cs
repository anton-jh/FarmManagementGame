using FarmGame.Client.Orders;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>The menus that a right click on a vehicle opens. In the planning view it changes the plan. Anywhere else it gives direct orders, and with Shift held they come after the other direct ones.</summary>
public sealed partial class VehicleMenu(FarmSimulation simulation, PlayerOrders orders, FarmyardOrders farmyard) : Control
{
    /// <param name="at">Where on the screen.</param>
    public void Open(Vehicle vehicle, Vector2 at) => HudMenu.Open(this, at, ToDoNow(vehicle).ToList());

    /// <param name="step">What was clicked in its row, or null for none. New steps go right behind it, or else to the end of the plan.</param>
    /// <param name="at">Where on the screen.</param>
    public void OpenPlan(Vehicle vehicle, StepId? step, Vector2 at) => HudMenu.Open(this, at, ToPlan(vehicle, step).ToList());

    private IEnumerable<HudMenuItem> ToDoNow(Vehicle vehicle)
    {
        var spot = new DirectSpot(vehicle);
        foreach (var item in ToContinue(vehicle, () => OrderTiming.Now).Concat(farmyard.Visit(spot)).Concat(farmyard.DetachAll(spot))) yield return item;
        yield return new HudMenuItem("Free up", () => LosePlan(vehicle, $"Free up {vehicle.Name} and clear its plan?", "Free up", () => orders.Give(CombinedOrders.FreeUp(vehicle))), () => OrderTiming.Now);
        if (vehicle.StandsAt is not null && spot.HasTrailer)
            yield return new HudMenuItem("Wait until the trailer is full or the harvest done", () => orders.Give(new AddWaitForTrailer(vehicle.Id) { At = spot.Place }), spot.Timing);
        foreach (var item in ToClear(vehicle, () => OrderTiming.Now)) yield return item;
    }

    private IEnumerable<HudMenuItem> ToPlan(Vehicle vehicle, StepId? step)
    {
        var spot = PlanSpot.After(vehicle, step);
        foreach (var item in ToContinue(vehicle, spot.Timing).Concat(farmyard.Visit(spot)).Concat(farmyard.DetachAll(spot))) yield return item;
        if (step is { } clicked && vehicle.Steps.Skip(vehicle.DirectCount).FirstOrDefault(s => s.Id == clicked) is { } planned)
            yield return new HudMenuItem($"Remove {HudText.Name(planned, simulation)}", () => orders.Give(new RemoveStep(vehicle.Id, clicked)), spot.Timing);
        foreach (var item in ToClear(vehicle, spot.Timing)) yield return item;
    }

    /// <summary>If its plan stops, or will, because direct orders have changed its implements.</summary>
    private IEnumerable<HudMenuItem> ToContinue(Vehicle vehicle, Func<OrderTiming> timing)
    {
        if (vehicle.Activity is Standing { Reason: WaitReason.ImplementsChanged } || (orders.IsForecastCurrent && orders.Forecast!.Of(vehicle.Id).Any(e => e.Reason == WaitReason.ImplementsChanged)))
            yield return new HudMenuItem("Continue plan anyway", () => orders.Give(new ContinuePlan(vehicle.Id)), timing);
    }

    private IEnumerable<HudMenuItem> ToClear(Vehicle vehicle, Func<OrderTiming> timing)
    {
        if (vehicle.HasPlan) yield return new HudMenuItem("Clear plan", () => LosePlan(vehicle, $"Clear the plan of {vehicle.Name}?", "Clear plan", () => orders.Give(new ClearPlan(vehicle.Id))), timing);
    }

    /// <summary>Asks first if there is a plan to lose.</summary>
    private void LosePlan(Vehicle vehicle, string question, string confirm, Action act)
    {
        if (vehicle.HasPlan) HudDialog.Confirm(this, question, Enumerable.Range(vehicle.DirectCount, vehicle.PlanCount).Select(i => HudText.Name(vehicle, i, simulation)).ToList(), confirm, act);
        else act();
    }
}
