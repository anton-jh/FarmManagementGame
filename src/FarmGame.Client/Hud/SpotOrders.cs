using FarmGame.Client.Orders;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Gives orders for a place in a vehicle's queue. Outside the planning view, it asks first if work would be lost or have to wait.</summary>
public sealed partial class SpotOrders : Control
{
    private readonly FarmSimulation _simulation;
    private readonly PlayerOrders _orders;
    private readonly OrderChain _chain = new();

    public SpotOrders(FarmSimulation simulation, PlayerOrders orders)
    {
        (_simulation, _orders) = (simulation, orders);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>The place that the keys say.</summary>
    public DirectSpot Direct(Vehicle vehicle) => new(vehicle, _chain);

    /// <param name="order">Finds the order for a place, which can be another one if the player chooses that when asked.</param>
    /// <param name="canBeLast">Whether to offer that when asking.</param>
    /// <returns>Whether it was given right away.</returns>
    public bool Give(OrderSpot at, Func<OrderSpot, QueueCommand> order, bool canBeLast = true)
    {
        if (at is not DirectSpot direct) return _orders.Give(order(at));
        var now = direct with { Chosen = direct.Timing };
        var command = order(now);
        // One that is refused anyway needs no question.
        var costs = _simulation.ProblemWith(command) is null ? CostsOf(command) : [];
        if (costs.Count == 0) return GiveNow(now, order);

        var replaces = now.Timing == OrderTiming.Replace && OrderCosts.Replacing(now.Vehicle).Count > 0;
        var choices = new List<DialogChoice> { new(replaces ? "Replace" : "Take it", default, () => GiveNow(now, order)) };
        if (replaces) choices.Add(new DialogChoice("Do first", KeyModifierMask.MaskCtrl, () => GiveNow(now with { Chosen = OrderTiming.First }, order)));
        if (canBeLast)
        {
            var last = now with { Chosen = OrderTiming.Last };
            choices.Add(new DialogChoice("Do last", KeyModifierMask.MaskShift, () => GiveNow(last, order), IsPossible: _simulation.ProblemWith(order(last)) is null));
        }
        HudDialog.Ask(this, replaces ? $"Replace what {now.Vehicle.Name} has to do?" : "Take the implement?", costs, choices);
        return false;
    }

    public override void _Process(double delta)
    {
        if (!Input.IsKeyPressed(Key.Ctrl)) _chain.End();
    }

    private bool GiveNow(DirectSpot at, Func<OrderSpot, QueueCommand> order)
    {
        if (!_orders.Give(order(at))) return false;
        if (at.Timing == OrderTiming.First) _chain.Add(at.Vehicle, _simulation.LastStep);
        return true;
    }

    private List<DialogList> CostsOf(QueueCommand command)
    {
        var vehicle = _simulation.Vehicles.First(v => v.Id == command.Vehicle);
        var costs = new List<DialogList>();
        if (command.At is QueuePlace.Replace) AddCost("will lose", vehicle, OrderCosts.Replacing(vehicle));
        foreach (var take in PlayerOrders.StepsOf(command).OfType<TakeImplement>())
            if (_simulation.HolderOf(take.Implement) is { } holder && holder != vehicle)
                AddCost($"will have to wait without {_simulation.Implement(take.Implement)!.Implement.Name}", holder, OrderCosts.Taking(holder, take.Implement));
        return costs;

        void AddCost(string what, Vehicle of, IReadOnlyList<int> places)
        {
            if (places.Count > 0) costs.Add(new DialogList($"{of.Name} {what}:", places.Select(i => HudText.Name(of, i, _simulation)).ToList()));
        }
    }
}
