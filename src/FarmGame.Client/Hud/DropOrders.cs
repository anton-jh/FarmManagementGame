using FarmGame.Client.Orders;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>What can be done with something that is dragged to something else. On the map and in windows, the keys held say where in the queue that goes. In the planning view, it goes where it is dropped.</summary>
public sealed class DropOrders(FarmSimulation simulation, PlayerOrders orders, SpotOrders spotOrders, FarmyardOrders farmyard, CopyOrders copyOrders)
{
    /// <param name="inHand">A <see cref="Vehicle"/>, the <see cref="PlanSpot"/> of a vehicle to be sent later, a <see cref="FarmImplement"/>, <see cref="GrabbedField"/>, <see cref="GrabbedFieldJobs"/>, <see cref="GrabbedJob"/> or <see cref="PlannedStep"/>.</param>
    /// <param name="target">A <see cref="Vehicle"/>, <see cref="FarmImplement"/>, <see cref="FarmyardArea"/>, <see cref="FieldPixels"/> or <see cref="PlanSpot"/>.</param>
    /// <param name="spot">Where on the map, in map pixels, if it is over the map.</param>
    public IReadOnlyList<HudMenuItem> At(object inHand, object target, (double X, double Y)? spot) => (inHand, target) switch
    {
        (Vehicle vehicle, _) => Send(spotOrders.Direct(vehicle), target, spot),
        (PlanSpot from, _) => Send(from, target, spot),
        (FarmImplement implement, Vehicle vehicle) => ToAttach(spotOrders.Direct(vehicle), implement),
        (FarmImplement implement, PlanSpot to) => ToAttach(to, implement),
        (FarmImplement implement, FieldPixels field) when HolderAt(implement) is { } holder && SpotOn(simulation.Field(field.Field.Id)!, spot) is var (x, y) =>
            [Item("Leave here", new AddLeaveImplement(holder.Vehicle.Id, implement.Implement.Id, field.Field.Id, x, y), holder)],
        (FarmImplement implement, FarmyardArea) when HolderAt(implement) is { } holder =>
            [Item("Detach in farmyard", new AddDetachImplement(holder.Vehicle.Id, implement.Implement.Id), holder)],
        (GrabbedField grabbed, PlanSpot to) => InPlan(grabbed, to),
        (GrabbedJob grabbed, PlanSpot to) => !grabbed.IsQueuedFor(to.Vehicle) && OnJob(to, grabbed.Job, grabbed.Role) is { } item ? [item] : [],
        (GrabbedFieldJobs grabbed, FieldPixels field) => copyOrders.To(grabbed.Field, simulation.Field(field.Field.Id)!),
        (PlannedStep moved, PlanSpot to) => ToMove(moved, to),
        _ => [],
    };

    /// <summary>The place for an order to the vehicle that has an implement, if it still has it there.</summary>
    private DirectSpot? HolderAt(FarmImplement implement) =>
        simulation.HolderOf(implement.Implement.Id) is { } holder && spotOrders.Direct(holder) is var at && at.Mounted.Has(implement.Implement.Id) ? at : null;

    /// <summary>What a vehicle can do at something, as an order in that place of its queue.</summary>
    private IReadOnlyList<HudMenuItem> Send(OrderSpot at, object target, (double X, double Y)? spot) => target switch
    {
        FieldPixels field => OnField(at, simulation.Field(field.Field.Id)!, spot),
        FarmyardArea => farmyard.Visit(at).ToList(),
        FarmImplement implement => ToAttach(at, implement),
        _ => [],
    };

    private List<HudMenuItem> OnField(OrderSpot at, FarmField field, (double X, double Y)? spot)
    {
        var (vehicle, id) = (at.Vehicle.Id, field.Pixels.Field.Id);
        var items = new List<HudMenuItem>();
        items.AddRange(OnJobs(at, field, JobRole.Work));
        if (CanWork(at)) items.AddRange(ToStartJob(at, field));
        items.AddRange(OnJobs(at, field, JobRole.Support));
        items.AddRange(OnJobs(at, field, JobRole.WaitFor));
        if (SpotOn(field, spot) is var (x, y)) items.Add(Item("Drive here", new AddDriveToSpot(vehicle, id, x, y), at));
        return items;
    }

    private IEnumerable<HudMenuItem> OnJobs(OrderSpot at, FarmField field, JobRole role) => field.Jobs.Select(job => OnJob(at, job, role)).OfType<HudMenuItem>();

    /// <summary>Doing something about a job there is, or null if the vehicle can't.</summary>
    private HudMenuItem? OnJob(OrderSpot at, FieldJob job, JobRole role)
    {
        var (vehicle, field) = (at.Vehicle.Id, job.Field.Pixels.Field.Id);
        StepCommand? command = role switch
        {
            _ when job.Field.Job(job.Id) is null => null,
            JobRole.Work => CanWork(at) ? new JoinJob(vehicle, field, job.Id) : null,
            JobRole.Support => new AddSupportJob(vehicle, field, job.Id) { At = at.Place } is var support && simulation.ProblemWith(support) is null ? support : null,
            JobRole.WaitFor => new AddWaitForJob(vehicle, field, job.Id),
            _ => throw new ArgumentOutOfRangeException(nameof(role), role, null),
        };
        return command is null ? null : JobItem(HudText.Name(role, job, simulation), command, at, () => new GrabbedJob(job, role));
    }

    private static bool CanWork(OrderSpot at) => at.Mounted.Items.Any(i => i.Implement.Work is not null);

    /// <summary>The ways to start a new job on a field, which follows the last one there or waits for it.</summary>
    private IEnumerable<HudMenuItem> ToStartJob(OrderSpot at, FarmField field)
    {
        var (vehicle, id) = (at.Vehicle.Id, field.Pixels.Field.Id);
        if (field.Jobs.Count == 0)
        {
            yield return NewJob("New job", JobStart.AfterEarlier);
            yield break;
        }
        yield return NewJob($"New job, follows job {field.Jobs.Count}", JobStart.Following);
        yield return NewJob(field.Jobs.Count == 1 ? "New job when that is done" : "New job when those are done", JobStart.AfterEarlier);

        // A new job comes after all the others.
        HudMenuItem NewJob(string text, JobStart start) => JobItem(text, new AddJob(vehicle, id, start), at, () => new GrabbedJob(field.Jobs[^1], JobRole.Work));
    }

    /// <summary>Every place an implement fits, and what would make way for it. If something else would stay attached, that can come off first.</summary>
    private List<HudMenuItem> ToAttach(OrderSpot at, FarmImplement subject)
    {
        var (vehicle, implement, mounted) = (at.Vehicle, subject.Implement, at.Mounted);
        if (mounted.Has(implement.Id)) return [];
        var places = mounted.PlacesFor(implement).ToList();
        var items = places.Select(place =>
        {
            var instead = mounted.At(place) is { } taken ? $" instead of {taken.Implement.Name}" : "";
            return new HudMenuItem($"{(places.Count == 1 ? "Attach" : HudText.Name(place, simulation))}{instead}", () => spotOrders.Give(at, spot => Attach(place, spot) with { At = spot.Place }), at.Timing);
        }).ToList();
        var ownPlaces = places.Where(p => p.Carrier is null && mounted.With(implement, p).Items.Count > 1).ToList();
        items.AddRange(ownPlaces.Select(place =>
            new HudMenuItem($"Detach all, then attach{(ownPlaces.Count == 1 ? "" : $": {HudText.Name(place, simulation)}")}", () => spotOrders.Give(at, spot => CombinedOrders.DetachAll(vehicle, spot.Place, Attach(place, spot))), at.Timing)));
        return items;

        // What comes later waits until nobody has it.
        StepCommand Attach(MountPlace place, OrderSpot spot) =>
            spot.Timing is OrderTiming.Replace or OrderTiming.First ? new TakeImplement(vehicle.Id, implement.Id, place) : new AddAttachImplement(vehicle.Id, implement.Id, place);
    }

    private List<HudMenuItem> InPlan(GrabbedField grabbed, PlanSpot to)
    {
        var items = OnField(to, grabbed.Field, (grabbed.XPx, grabbed.YPx));
        items.AddRange(to.Mounted.Items.Select(i =>
            Item($"Leave {i.Implement.Name} here", new AddLeaveImplement(to.Vehicle.Id, i.Implement.Id, grabbed.Field.Pixels.Field.Id, grabbed.XPx, grabbed.YPx), to)));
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
            if (to.WaitUntilMs is { } untilMs) commands.Add(new AddWaitUntil(to.Vehicle.Id, untilMs) { At = new QueuePlace.InQueue(to.Vehicle.Steps.Count - (isOwn ? 1 : 0)) });
            orders.Give(commands);
        }, to.Timing)];
    }

    private static (double X, double Y)? SpotOn(FarmField field, (double X, double Y)? spot) => spot is var (x, y) && field.Has(x, y) ? (x, y) : null;

    /// <param name="given">Finds the job right after the command was accepted.</param>
    private HudMenuItem JobItem(string text, StepCommand command, OrderSpot at, Func<GrabbedJob> given)
    {
        GrabbedJob? job = null;
        return new HudMenuItem(text, () => job = spotOrders.Give(at, spot => command with { At = spot.Place }) ? given() : null, at.Timing, Job: at is PlanSpot ? () => job : null);
    }

    private HudMenuItem Item(string text, StepCommand command, OrderSpot at) => new(text, () => spotOrders.Give(at, spot => command with { At = spot.Place }), at.Timing);
}
