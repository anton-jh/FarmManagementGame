using FarmGame.Client.Orders;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>What can be done with something that is dragged to something else. On the map and in windows that gives direct orders, and in the planning view it changes the plan.</summary>
public sealed class DropOrders(FarmSimulation simulation, PlayerOrders orders)
{
    /// <param name="inHand">A <see cref="Vehicle"/>, <see cref="FarmImplement"/>, <see cref="GrabbedField"/> or <see cref="PlannedStep"/>.</param>
    /// <param name="target">A <see cref="Vehicle"/>, <see cref="FarmImplement"/>, <see cref="FarmyardArea"/>, <see cref="FieldPixels"/> or <see cref="PlanSpot"/>.</param>
    /// <param name="spot">Where on the map, in map pixels, if it is over the map.</param>
    /// <param name="detachFirst">Whether a vehicle takes off everything else before it attaches something.</param>
    public IReadOnlyList<HudMenuItem> At(object inHand, object target, (double X, double Y)? spot, bool detachFirst) => (inHand, target) switch
    {
        (Vehicle vehicle, FieldPixels field) => OnField(vehicle, simulation.Field(field.Field.Id)!, spot, MountedForDirect(vehicle), DirectPlace),
        (Vehicle vehicle, FarmyardArea) => AtFarmyard(vehicle),
        (Vehicle vehicle, FarmImplement implement) => ToAttach(vehicle, implement, detachFirst),
        (FarmImplement implement, Vehicle vehicle) => ToAttach(vehicle, implement, detachFirst),
        (FarmImplement implement, FieldPixels field) when simulation.HolderOf(implement.Implement.Id) is { } holder && SpotOn(simulation.Field(field.Field.Id)!, spot) is var (x, y) =>
            [Item("Leave here", new AddLeaveImplement(holder.Id, implement.Implement.Id, field.Field.Id, x, y), DirectPlace)],
        (FarmImplement implement, FarmyardArea) when simulation.HolderOf(implement.Implement.Id) is { } holder =>
            [Item("Detach in farmyard", new AddDetachImplement(holder.Id, implement.Implement.Id), DirectPlace)],
        (FarmImplement implement, PlanSpot to) => ToPlaces(to.Mounted, implement.Implement, place => orders.Give(new AddAttachImplement(to.Vehicle.Id, implement.Implement.Id, place) { At = to.Place })),
        (GrabbedField grabbed, PlanSpot to) => InPlan(grabbed, to),
        (PlannedStep moved, PlanSpot to) => ToMove(moved, to),
        _ => [],
    };

    private static QueuePlace DirectPlace() => PlayerOrders.DirectPlace;

    private static MountedImplements MountedForDirect(Vehicle vehicle) => vehicle.MountedBefore(PlayerOrders.DirectPlace == QueuePlace.AfterDirect ? vehicle.DirectCount : 0);

    /// <param name="mounted">What the vehicle has attached by then.</param>
    /// <param name="place">Found when something is chosen.</param>
    private List<HudMenuItem> OnField(Vehicle vehicle, FarmField field, (double X, double Y)? spot, MountedImplements mounted, Func<QueuePlace> place)
    {
        var id = field.Pixels.Field.Id;
        var items = new List<HudMenuItem>();
        if (mounted.Items.Any(i => i.Implement.Work is not null)) items.AddRange(ToWork(vehicle, field, place));
        if (mounted.Items.Any(i => i.Implement.Tank is not null))
            items.AddRange(field.Jobs.Where(IsHarvested).Select(job => Item($"Support {HudText.JobName(job, simulation)}", new AddSupportJob(vehicle.Id, id, job.Id), place)));
        items.AddRange(field.Jobs.Select(job => Item($"Wait for {HudText.JobName(job, simulation)}", new AddWaitForJob(vehicle.Id, id, job.Id), place)));
        if (SpotOn(field, spot) is var (x, y)) items.Add(Item("Drive here", new AddDriveToSpot(vehicle.Id, id, x, y), place));
        return items;
    }

    /// <summary>The ways to work on a field: a job there is, or a new one, which follows the last job or waits for it.</summary>
    private IEnumerable<HudMenuItem> ToWork(Vehicle vehicle, FarmField field, Func<QueuePlace> place)
    {
        var id = field.Pixels.Field.Id;
        foreach (var job in field.Jobs) yield return Item($"Join {HudText.JobName(job, simulation)}", new JoinJob(vehicle.Id, id, job.Id), place);
        if (field.Jobs.Count == 0)
        {
            yield return Item("New job", new AddJob(vehicle.Id, id), place);
            yield break;
        }
        yield return Item($"New job, follows job {field.Jobs.Count}", new AddJob(vehicle.Id, id, JobStart.Following), place);
        yield return Item(field.Jobs.Count == 1 ? "New job when that is done" : "New job when those are done", new AddJob(vehicle.Id, id), place);
    }

    private bool IsHarvested(FieldJob job) => simulation.Vehicles.Any(v => v.Tank is not null && v.Steps.Any(s => s is WorkField work && work.Job == job.Id));

    private List<HudMenuItem> AtFarmyard(Vehicle vehicle)
    {
        var items = new List<HudMenuItem>();
        if (vehicle.ParkedIn is null) items.Add(Item("Go to farmyard", new AddDriveToFarmyard(vehicle.Id), DirectPlace));
        if (vehicle.CanCarryGrain) items.Add(Item("Empty at farmyard", new AddEmptyAtFarmyard(vehicle.Id), DirectPlace));
        return items;
    }

    private IReadOnlyList<HudMenuItem> ToAttach(Vehicle vehicle, FarmImplement subject, bool detachFirst)
    {
        var implement = subject.Implement;
        var holder = simulation.HolderOf(implement.Id);
        if (holder == vehicle) return [];
        var mounted = MountedForDirect(vehicle);
        if (detachFirst) mounted = mounted.Items.Aggregate(mounted, (left, item) => left.Without(item.Implement.Id));
        return ToPlaces(mounted, implement, Attach);

        void Attach(MountPlace place)
        {
            var at = PlayerOrders.DirectPlace;
            var commands = new List<Command>();
            // Whoever has it leaves it where it is.
            if (holder is not null) commands.Add(new AddDetachInPlace(holder.Id, implement.Id) { At = at });
            var detaches = detachFirst ? DirectOrders.DetachAll(vehicle, at) : [];
            commands.AddRange(detaches);
            commands.Add(new AddAttachImplement(vehicle.Id, implement.Id, place) { At = detaches.Count > 0 ? QueuePlace.AfterDirect : at });
            orders.Give(commands);
        }
    }

    /// <summary>Every place an implement fits, and what would make way for it.</summary>
    private IReadOnlyList<HudMenuItem> ToPlaces(MountedImplements mounted, Implement implement, Action<MountPlace> attach)
    {
        if (mounted.Has(implement.Id)) return [];
        var places = mounted.PlacesFor(implement).ToList();
        return places.Select(place =>
        {
            var instead = mounted.At(place) is { } taken ? $" instead of {taken.Implement.Name}" : "";
            return new HudMenuItem($"{(places.Count == 1 ? "Attach" : HudText.Name(place, simulation))}{instead}", () => attach(place));
        }).ToList();
    }

    private List<HudMenuItem> InPlan(GrabbedField grabbed, PlanSpot to)
    {
        var mounted = to.Mounted;
        var items = OnField(to.Vehicle, grabbed.Field, (grabbed.XPx, grabbed.YPx), mounted, () => to.Place);
        items.AddRange(mounted.Items.Select(i =>
            Item($"Leave {i.Implement.Name} here", new AddLeaveImplement(to.Vehicle.Id, i.Implement.Id, grabbed.Field.Pixels.Field.Id, grabbed.XPx, grabbed.YPx), () => to.Place)));
        return items;
    }

    private List<HudMenuItem> ToMove(PlannedStep moved, PlanSpot to)
    {
        var (from, id) = (moved.Vehicle, moved.Step.Id);
        var now = from.Steps.TakeWhile(s => s.Id != id).Count();
        if (now == from.Steps.Count) return [];
        var isOwn = to.Vehicle == from;
        var position = to.IndexWithout(id);
        if (isOwn && to.WaitUntilMs is null && position == now) return [];
        return [new HudMenuItem("Move", () =>
        {
            var commands = new List<Command> { isOwn ? new MoveStep(from.Id, id, position) : new GiveStep(from.Id, id, to.Vehicle.Id, to.Place) };
            // The step is the last one by then.
            if (to.WaitUntilMs is { } untilMs) commands.Add(new AddWaitUntil(to.Vehicle.Id, untilMs) { At = new QueuePlace.InPlan(to.Vehicle.PlanCount - (isOwn ? 1 : 0)) });
            orders.Give(commands);
        })];
    }

    private static (double X, double Y)? SpotOn(FarmField field, (double X, double Y)? spot) => spot is var (x, y) && field.Has(x, y) ? (x, y) : null;

    private HudMenuItem Item(string text, StepCommand command, Func<QueuePlace> place) => new(text, () => orders.Give(command with { At = place() }));
}
