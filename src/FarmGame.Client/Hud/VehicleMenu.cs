using FarmGame.Client.Orders;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>The menus that a right click on a vehicle opens. In the planning view, orders go where the player clicked. Anywhere else, the keys held say where in the queue they go.</summary>
public sealed partial class VehicleMenu(FarmSimulation simulation, PlayerOrders orders, SpotOrders spotOrders, FarmyardOrders farmyard) : Control
{
    /// <param name="at">Where on the screen.</param>
    public void Open(Vehicle vehicle, Vector2 at) => OrderMenu.Open(this, at, () => new OrderChoices(vehicle.Name, OrderMark.ByKeys, ToDoNow(vehicle).ToList()), option => option.Chosen());

    /// <param name="step">What was clicked in its row, or null for none. New steps go right behind it, or else to the end of the queue.</param>
    /// <param name="at">Where on the screen.</param>
    public void OpenPlan(Vehicle vehicle, StepId? step, Vector2 at) =>
        OrderMenu.Open(this, at, () => new OrderChoices(vehicle.Name, OrderTiming.Planned, ToPlan(vehicle, step).ToList()), option => option.Chosen());

    private IEnumerable<RingOption> ToDoNow(Vehicle vehicle)
    {
        var spot = spotOrders.Direct(vehicle);
        foreach (var option in ToContinue(vehicle).Concat(farmyard.Visit(spot)).Concat(farmyard.DetachAll(spot))) yield return option;
        if (simulation.ProblemWith(new AddWaitForTrailer(vehicle.Id) { At = spot.Place }) is null)
            yield return new RingOption(RingPlace.UpRight, MenuIcon.Wait, "Wait for full trailer",
                new OrderOption("Wait until the trailer is full or the harvest done", () => spotOrders.Give(spot, at => new AddWaitForTrailer(vehicle.Id) { At = at.Place }), spot.Timing));
        yield return new RingOption(RingPlace.DownRight, MenuIcon.Park, "Free up",
            new OrderOption("Clear the queue, empty, detach all and park", () => LoseQueue(vehicle, $"Free up {vehicle.Name}?", "Free up", () => orders.Give(CombinedOrders.FreeUp(vehicle))), OrderTiming.Replace), LosesWork: true);
        foreach (var option in ToClear(vehicle)) yield return option;
    }

    private IEnumerable<RingOption> ToPlan(Vehicle vehicle, StepId? step)
    {
        var spot = PlanSpot.After(vehicle, step);
        foreach (var option in ToContinue(vehicle).Concat(farmyard.Visit(spot)).Concat(farmyard.DetachAll(spot))) yield return option;
        if (step is { } clicked && vehicle.Steps.FirstOrDefault(s => s.Id == clicked) is { } queued)
            yield return new RingOption(RingPlace.Down, MenuIcon.Remove, "Remove step", new OrderOption($"Remove {HudText.Name(queued, simulation)}", () => orders.Give(new RemoveStep(vehicle.Id, clicked))), LosesWork: true);
        foreach (var option in ToClear(vehicle)) yield return option;
    }

    /// <summary>If its work stops, or will, because its implements have changed.</summary>
    private IEnumerable<RingOption> ToContinue(Vehicle vehicle)
    {
        if (vehicle.Activity is Standing { Reason: WaitReason.ImplementsChanged } || (orders.IsForecastCurrent && orders.Forecast!.Of(vehicle.Id).Any(e => e.Reason == WaitReason.ImplementsChanged)))
            yield return new RingOption(RingPlace.Up, MenuIcon.Continue, "Continue work anyway", new OrderOption("Continue work with the implements it has", () => orders.Give(new ContinueWork(vehicle.Id))));
    }

    private IEnumerable<RingOption> ToClear(Vehicle vehicle)
    {
        if (vehicle.Steps.Count > 0)
            yield return new RingOption(RingPlace.DownLeft, MenuIcon.Clear, "Clear queue",
                new OrderOption("Clear the whole queue", () => LoseQueue(vehicle, $"Clear the queue of {vehicle.Name}?", "Clear queue", () => orders.Give(new ClearQueue(vehicle.Id)))), LosesWork: true);
    }

    /// <summary>Asks first if there is much to lose.</summary>
    private void LoseQueue(Vehicle vehicle, string question, string confirm, Action act)
    {
        var lost = OrderCosts.Replacing(vehicle).Select(i => HudText.Name(vehicle, i, simulation)).ToList();
        if (lost.Count > 0) HudDialog.Confirm(this, question, lost, confirm, act);
        else act();
    }
}
