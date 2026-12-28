using FarmGame.Client.Orders;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>What can be done with something that is dragged to something else. On the map and in windows that gives direct orders, and in the planning view it changes the plan.</summary>
public sealed class DropOrders(FarmSimulation simulation, PlayerOrders orders, FarmyardOrders farmyard)
{
    /// <param name="inHand">A <see cref="Vehicle"/>, the <see cref="PlanSpot"/> of a vehicle to be sent later, a <see cref="FarmImplement"/>, <see cref="GrabbedField"/>, <see cref="GrabbedJob"/> or <see cref="PlannedStep"/>.</param>
    /// <param name="target">A <see cref="Vehicle"/>, <see cref="FarmImplement"/>, <see cref="FarmyardArea"/>, <see cref="FieldPixels"/> or <see cref="PlanSpot"/>.</param>
    /// <param name="spot">Where on the map, in map pixels, if it is over the map.</param>
    /// <param name="detachFirst">Whether a vehicle takes off everything else before it attaches something.</param>
    public IReadOnlyList<HudMenuItem> At(object inHand, object target, (double X, double Y)? spot, bool detachFirst) => (inHand, target) switch
    {
        (Vehicle vehicle, _) => Send(new DirectSpot(vehicle), target, spot, detachFirst),
        (PlanSpot from, _) => Send(from, target, spot, detachFirst),
        (FarmImplement implement, Vehicle vehicle) => ToAttach(new DirectSpot(vehicle), implement, detachFirst),
        (FarmImplement implement, PlanSpot to) => ToAttach(to, implement, detachFirst),
        (FarmImplement implement, FieldPixels field) when simulation.HolderOf(implement.Implement.Id) is { } holder && SpotOn(simulation.Field(field.Field.Id)!, spot) is var (x, y) =>
            [Item("Leave here", new AddLeaveImplement(holder.Id, implement.Implement.Id, field.Field.Id, x, y), new DirectSpot(holder))],
        (FarmImplement implement, FarmyardArea) when simulation.HolderOf(implement.Implement.Id) is { } holder =>
            [Item("Detach in farmyard", new AddDetachImplement(holder.Id, implement.Implement.Id), new DirectSpot(holder))],
        (GrabbedField grabbed, PlanSpot to) => InPlan(grabbed, to),
        (GrabbedJob grabbed, PlanSpot to) => !grabbed.IsQueuedFor(to.Vehicle) && OnJob(to, grabbed.Job, grabbed.Role) is { } item ? [item] : [],
        (PlannedStep moved, PlanSpot to) => ToMove(moved, to),
        _ => [],
    };

    /// <summary>What a vehicle can do at something, as an order in that place of its queue.</summary>
    private IReadOnlyList<HudMenuItem> Send(OrderSpot at, object target, (double X, double Y)? spot, bool detachFirst) => target switch
    {
        FieldPixels field => OnField(at, simulation.Field(field.Field.Id)!, spot),
        FarmyardArea => farmyard.Visit(at).ToList(),
        FarmImplement implement => ToAttach(at, implement, detachFirst),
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
            JobRole.Support => at.HasTrailer && IsHarvested(job) ? new AddSupportJob(vehicle, field, job.Id) : null,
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

    private bool IsHarvested(FieldJob job) => simulation.Vehicles.Any(v => v.Tank is not null && v.Steps.Any(s => s is WorkField work && work.Job == job.Id));

    /// <summary>Every place an implement fits, and what would make way for it.</summary>
    private List<HudMenuItem> ToAttach(OrderSpot at, FarmImplement subject, bool detachFirst)
    {
        var implement = subject.Implement;
        var mounted = at.Mounted;
        if (mounted.Has(implement.Id)) return [];
        if (detachFirst) mounted = mounted.Items.Aggregate(mounted, (left, item) => left.Without(item.Implement.Id));
        var places = mounted.PlacesFor(implement).ToList();
        return places.Select(place =>
        {
            var instead = mounted.At(place) is { } taken ? $" instead of {taken.Implement.Name}" : "";
            return new HudMenuItem($"{(places.Count == 1 ? "Attach" : HudText.Name(place, simulation))}{instead}", () => Attach(place), at.Timing);
        }).ToList();

        void Attach(MountPlace place)
        {
            var (vehicle, first) = (at.Vehicle, at.Place);
            var commands = new List<Command>();
            // For a direct order, whoever has it leaves it where it is.
            if (at is DirectSpot && simulation.HolderOf(implement.Id) is { } holder && holder != vehicle) commands.Add(new AddDetachInPlace(holder.Id, implement.Id) { At = first });
            var detaches = detachFirst ? CombinedOrders.DetachAll(vehicle, first) : [];
            commands.AddRange(detaches);
            commands.Add(new AddAttachImplement(vehicle.Id, implement.Id, place) { At = first.After(detaches.Count) });
            orders.Give(commands);
        }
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
            if (to.WaitUntilMs is { } untilMs) commands.Add(new AddWaitUntil(to.Vehicle.Id, untilMs) { At = new QueuePlace.InPlan(to.Vehicle.PlanCount - (isOwn ? 1 : 0)) });
            orders.Give(commands);
        }, to.Timing)];
    }

    private static (double X, double Y)? SpotOn(FarmField field, (double X, double Y)? spot) => spot is var (x, y) && field.Has(x, y) ? (x, y) : null;

    /// <param name="given">Finds the job right after the command was accepted.</param>
    private HudMenuItem JobItem(string text, StepCommand command, OrderSpot at, Func<GrabbedJob> given)
    {
        GrabbedJob? job = null;
        return new HudMenuItem(text, () => job = orders.Give(command with { At = at.Place }) ? given() : null, at.Timing, Job: at is PlanSpot ? () => job : null);
    }

    private HudMenuItem Item(string text, StepCommand command, OrderSpot at) => new(text, () => orders.Give(command with { At = at.Place }), at.Timing);
}
