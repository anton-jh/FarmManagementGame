using FarmGame.Client.Orders;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>What a vehicle or an implement can do at something it is dragged to.</summary>
public sealed class MachineOrders(FarmSimulation simulation, PlayerOrders orders)
{
    /// <param name="machine">The <see cref="Vehicle"/> or <see cref="FarmImplement"/> that is dragged.</param>
    /// <param name="target">A <see cref="Vehicle"/>, <see cref="FarmImplement"/>, <see cref="FarmyardArea"/> or <see cref="FieldPixels"/>.</param>
    /// <param name="spot">Where on the map, in map pixels, if it is over the map.</param>
    /// <param name="detachFirst">Whether a vehicle takes off everything else before it attaches something.</param>
    public IReadOnlyList<HudMenuItem> At(object machine, object target, (double X, double Y)? spot, bool detachFirst) => (machine, target) switch
    {
        (Vehicle vehicle, FieldPixels field) => OnField(vehicle, simulation.Field(field.Field.Id)!, spot),
        (Vehicle vehicle, FarmyardArea) => AtFarmyard(vehicle),
        (Vehicle vehicle, FarmImplement implement) => ToAttach(vehicle, implement, detachFirst),
        (FarmImplement implement, Vehicle vehicle) => ToAttach(vehicle, implement, detachFirst),
        (FarmImplement implement, FieldPixels field) when simulation.HolderOf(implement.Implement.Id) is { } holder && SpotOn(simulation.Field(field.Field.Id)!, spot) is var (x, y) =>
            [Item("Leave here", at => new AddLeaveImplement(holder.Id, implement.Implement.Id, field.Field.Id, x, y) { At = at })],
        (FarmImplement implement, FarmyardArea) when simulation.HolderOf(implement.Implement.Id) is { } holder =>
            [Item("Detach in farmyard", at => new AddDetachImplement(holder.Id, implement.Implement.Id) { At = at })],
        _ => [],
    };

    /// <summary>The ways to work on a field: a job there is, or a new one, which follows the last job or waits for it.</summary>
    /// <param name="place">Found when one is chosen.</param>
    public IEnumerable<HudMenuItem> ToWork(Vehicle vehicle, FarmField field, Func<QueuePlace> place)
    {
        var id = field.Pixels.Field.Id;
        foreach (var job in field.Jobs)
            yield return new HudMenuItem($"Join {HudText.JobName(job, simulation)}", () => orders.Give(new JoinJob(vehicle.Id, id, job.Id) { At = place() }));
        if (field.Jobs.Count == 0)
        {
            yield return NewJob("New job", JobStart.AfterEarlier);
            yield break;
        }
        yield return NewJob($"New job, follows job {field.Jobs.Count}", JobStart.Following);
        yield return NewJob(field.Jobs.Count == 1 ? "New job when that is done" : "New job when those are done", JobStart.AfterEarlier);

        HudMenuItem NewJob(string text, JobStart start) => new(text, () => orders.Give(new AddJob(vehicle.Id, id, start) { At = place() }));
    }

    private List<HudMenuItem> OnField(Vehicle vehicle, FarmField field, (double X, double Y)? spot)
    {
        var id = field.Pixels.Field.Id;
        var mounted = vehicle.MountedBefore(PlayerOrders.DirectPlace == QueuePlace.AfterDirect ? vehicle.DirectCount : 0);
        var items = new List<HudMenuItem>();
        if (mounted.Items.Any(i => i.Implement.Work is not null)) items.AddRange(ToWork(vehicle, field, () => PlayerOrders.DirectPlace));
        if (mounted.Items.Any(i => i.Implement.Tank is not null))
            items.AddRange(field.Jobs.Where(IsHarvested).Select(job => Item($"Support {HudText.JobName(job, simulation)}", at => new AddSupportJob(vehicle.Id, id, job.Id) { At = at })));
        items.AddRange(field.Jobs.Select(job => Item($"Wait for {HudText.JobName(job, simulation)}", at => new AddWaitForJob(vehicle.Id, id, job.Id) { At = at })));
        if (SpotOn(field, spot) is var (x, y)) items.Add(Item("Drive here", at => new AddDriveToSpot(vehicle.Id, id, x, y) { At = at }));
        return items;
    }

    private bool IsHarvested(FieldJob job) => simulation.Vehicles.Any(v => v.Tank is not null && v.Steps.Any(s => s is WorkField work && work.Job == job.Id));

    private List<HudMenuItem> AtFarmyard(Vehicle vehicle)
    {
        var items = new List<HudMenuItem>();
        if (vehicle.ParkedIn is null) items.Add(Item("Go to farmyard", at => new AddDriveToFarmyard(vehicle.Id) { At = at }));
        if (vehicle.CanCarryGrain) items.Add(Item("Empty at farmyard", at => new AddEmptyAtFarmyard(vehicle.Id) { At = at }));
        return items;
    }

    private List<HudMenuItem> ToAttach(Vehicle vehicle, FarmImplement subject, bool detachFirst)
    {
        var implement = subject.Implement;
        var holder = simulation.HolderOf(implement.Id);
        if (holder == vehicle) return [];
        var mounted = vehicle.MountedBefore(PlayerOrders.DirectPlace == QueuePlace.AfterDirect ? vehicle.DirectCount : 0);
        if (detachFirst) mounted = mounted.Items.Aggregate(mounted, (left, item) => left.Without(item.Implement.Id));
        var places = mounted.PlacesFor(implement).ToList();
        return places.Select(place =>
        {
            var instead = mounted.At(place) is { } taken ? $" instead of {taken.Implement.Name}" : "";
            return new HudMenuItem($"{(places.Count == 1 ? "Attach" : HudText.Name(place, simulation))}{instead}", () => Attach(place));
        }).ToList();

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

    private static (double X, double Y)? SpotOn(FarmField field, (double X, double Y)? spot) => spot is var (x, y) && field.Has(x, y) ? (x, y) : null;

    private HudMenuItem Item(string text, Func<QueuePlace, Command> command) => new(text, () => orders.Give(command(PlayerOrders.DirectPlace)));
}
