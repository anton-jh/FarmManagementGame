using FarmGame.Client.Orders;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>What can be done with something that is dragged to something else. On the map and in windows, the keys held say where in the queue that goes. In the planning view, it goes where it is dropped.</summary>
public sealed class DropOrders(FarmSimulation simulation, PlayerOrders orders, SpotOrders spotOrders, FarmyardOrders farmyard, JobChoices jobs, CopyOrders copyOrders)
{
    /// <param name="inHand">A <see cref="Vehicle"/>, the <see cref="PlanSpot"/> of a vehicle to be sent later, a <see cref="FarmImplement"/>, <see cref="GrabbedField"/>, <see cref="GrabbedFieldJobs"/>, <see cref="GrabbedJob"/> or <see cref="PlannedStep"/>.</param>
    /// <param name="target">A <see cref="Vehicle"/>, <see cref="FarmImplement"/>, <see cref="FarmyardArea"/>, <see cref="FieldPixels"/> or <see cref="PlanSpot"/>.</param>
    /// <param name="spot">Where on the map, in map pixels, if it is over the map.</param>
    public OrderChoices At(object inHand, object target, (double X, double Y)? spot) => (inHand, target) switch
    {
        (Vehicle vehicle, _) => Send(spotOrders.Direct(vehicle), target, spot),
        (PlanSpot from, _) => Send(from, target, spot),
        (FarmImplement implement, Vehicle vehicle) => ToAttach(spotOrders.Direct(vehicle), implement),
        (FarmImplement implement, PlanSpot to) => ToAttach(to, implement),
        (FarmImplement implement, FieldPixels field) when HolderAt(implement) is { } holder && SpotOn(simulation.Field(field.Field.Id)!, spot) is var (x, y) =>
            Just(holder, "Leave here", new AddLeaveImplement(holder.Vehicle.Id, implement.Implement.Id, field.Field.Id, x, y)),
        (FarmImplement implement, FarmyardArea) when HolderAt(implement) is { } holder =>
            Just(holder, "Detach in farmyard", new AddDetachImplement(holder.Vehicle.Id, implement.Implement.Id)),
        (GrabbedField grabbed, PlanSpot to) => InPlan(grabbed, to),
        (GrabbedJob grabbed, PlanSpot to) => jobs.Again(grabbed, to) is { } again ? OrderChoices.Just(to.Vehicle.Name, again) : OrderChoices.None,
        (GrabbedFieldJobs grabbed, FieldPixels field) => copyOrders.To(grabbed.Field, simulation.Field(field.Field.Id)!),
        (PlannedStep moved, PlanSpot to) => ToMove(moved, to),
        _ => OrderChoices.None,
    };

    /// <summary>The place for an order to the vehicle that has an implement, if it still has it there.</summary>
    private DirectSpot? HolderAt(FarmImplement implement) =>
        simulation.HolderOf(implement.Implement.Id) is { } holder && spotOrders.Direct(holder) is var at && at.Mounted.Has(implement.Implement.Id) ? at : null;

    /// <summary>What a vehicle can do at something, as an order in that place of its queue.</summary>
    private OrderChoices Send(OrderSpot at, object target, (double X, double Y)? spot) => target switch
    {
        FieldPixels field => OnField(at, simulation.Field(field.Field.Id)!, spot),
        FarmyardArea => new OrderChoices(at.Vehicle.Name, at.Timing, farmyard.Visit(at).ToList()),
        FarmImplement implement => ToAttach(at, implement),
        _ => OrderChoices.None,
    };

    /// <param name="others">What else can be done there.</param>
    private OrderChoices OnField(OrderSpot at, FarmField field, (double X, double Y)? spot, params IEnumerable<RingOption> others)
    {
        var ring = others.ToList();
        if (SpotOn(field, spot) is var (x, y)) ring.Add(new RingOption(RingPlace.Left, MenuIcon.Spot, "Drive here", Option("Drive to this spot", new AddDriveToSpot(at.Vehicle.Id, field.Pixels.Field.Id, x, y), at)));
        return new OrderChoices($"{at.Vehicle.Name} on {field}", at.Timing, ring, jobs.On(field, at));
    }

    /// <summary>Every place an implement fits, and what would make way for it. If something else would stay attached, that can come off first.</summary>
    private OrderChoices ToAttach(OrderSpot at, FarmImplement subject)
    {
        var (vehicle, implement, mounted) = (at.Vehicle, subject.Implement, at.Mounted);
        if (mounted.Has(implement.Id)) return OrderChoices.None;
        var places = mounted.PlacesFor(implement).ToList();
        var ring = places.Select((place, i) =>
        {
            var instead = mounted.At(place) is { } taken ? $" instead of {taken.Implement.Name}" : "";
            var text = $"{(places.Count == 1 ? "Attach" : HudText.Name(place, simulation))}{instead}";
            return new RingOption(RingPlace.InTurn(RingSide.Right, i), MenuIcon.Attach, text, new OrderOption(text, () => spotOrders.Give(at, spot => Attach(place, spot) with { At = spot.Place }), at.Timing));
        }).ToList();
        var ownPlaces = places.Where(p => p.Carrier is null && mounted.With(implement, p).Items.Count > 1).ToList();
        ring.AddRange(ownPlaces.Select((place, i) =>
        {
            var text = $"Detach all, then attach{(ownPlaces.Count == 1 ? "" : $": {HudText.Name(place, simulation)}")}";
            return new RingOption(RingPlace.InTurn(RingSide.Left, i), MenuIcon.Swap, text,
                new OrderOption(text, () => spotOrders.Give(at, spot => CombinedOrders.DetachAll(vehicle, spot.Place, Attach(place, spot))), at.Timing));
        }));
        return new OrderChoices($"{implement.Name} to {vehicle.Name}", at.Timing, ring);

        // What comes later waits until nobody has it.
        StepCommand Attach(MountPlace place, OrderSpot spot) =>
            spot.Timing is OrderTiming.Replace or OrderTiming.First ? new TakeImplement(vehicle.Id, implement.Id, place) : new AddAttachImplement(vehicle.Id, implement.Id, place);
    }

    private OrderChoices InPlan(GrabbedField grabbed, PlanSpot to) =>
        // The place level with the pointer is for driving there.
        OnField(to, grabbed.Field, (grabbed.XPx, grabbed.YPx), to.Mounted.Items.Select((mounted, i) =>
        {
            var text = $"Leave {mounted.Implement.Name} here";
            return new RingOption(RingPlace.InTurn(RingSide.Left, i + 1), MenuIcon.Leave, text,
                Option(text, new AddLeaveImplement(to.Vehicle.Id, mounted.Implement.Id, grabbed.Field.Pixels.Field.Id, grabbed.XPx, grabbed.YPx), to));
        }));

    private OrderChoices ToMove(PlannedStep moved, PlanSpot to)
    {
        var (from, id) = (moved.Vehicle, moved.Step.Id);
        var now = from.Steps.TakeWhile(s => s.Id != id).Count();
        if (now == from.Steps.Count) return OrderChoices.None;
        var isOwn = to.Vehicle == from;
        var position = to.IndexWithout(id);
        if (isOwn && to.WaitUntilMs is null && position == now) return OrderChoices.None;
        return OrderChoices.Just(to.Vehicle.Name, new OrderOption("Move", () =>
        {
            var commands = new List<Command> { isOwn ? new MoveStep(from.Id, id, position) : new GiveStep(from.Id, id, to.Vehicle.Id, to.Place) };
            // The step is the last one by then.
            if (to.WaitUntilMs is { } untilMs) commands.Add(new AddWaitUntil(to.Vehicle.Id, untilMs) { At = new QueuePlace.InQueue(to.Vehicle.Steps.Count - (isOwn ? 1 : 0)) });
            orders.Give(commands);
        }, to.Timing));
    }

    private static (double X, double Y)? SpotOn(FarmField field, (double X, double Y)? spot) => spot is var (x, y) && field.Has(x, y) ? (x, y) : null;

    private OrderChoices Just(OrderSpot at, string text, StepCommand command) => OrderChoices.Just(at.Vehicle.Name, Option(text, command, at));

    private OrderOption Option(string text, StepCommand command, OrderSpot at) => new(text, () => spotOrders.Give(at, spot => command with { At = spot.Place }), at.Timing);
}
