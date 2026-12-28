using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

/// <summary>Direct orders that take several commands, to be applied one after the other at the same time (07, Queue and jobs).</summary>
public static class DirectOrders
{
    /// <summary>Has a vehicle leave everything attached to it in the farmyard.</summary>
    /// <param name="at">The place of the first one. The others follow it.</param>
    public static IReadOnlyList<Command> DetachAll(Vehicle vehicle, QueuePlace.Direct at) => Detach(vehicle, vehicle.MountedBefore(vehicle.StepsBefore(at)), at).ToList();

    /// <summary>Makes a vehicle ready for anything: parked in the farmyard, without grain, implements or anything to do.</summary>
    public static IReadOnlyList<Command> FreeUp(Vehicle vehicle)
    {
        var commands = new List<Command>();
        // Before the orders, which can be done at once and would let the plan go on.
        if (vehicle.HasPlan) commands.Add(new ClearPlan(vehicle.Id));
        // Emptying alone wouldn't bring it home without grain.
        commands.Add(new AddDriveToFarmyard(vehicle.Id) { At = QueuePlace.Now });
        if (vehicle.CanCarryGrain) commands.Add(new AddEmptyAtFarmyard(vehicle.Id) { At = QueuePlace.AfterDirect });
        commands.AddRange(Detach(vehicle, vehicle.Mounted, QueuePlace.AfterDirect));
        return commands;
    }

    /// <summary>What is attached to another implement comes off with it.</summary>
    private static IEnumerable<Command> Detach(Vehicle vehicle, MountedImplements mounted, QueuePlace.Direct first) =>
        mounted.Items.Where(i => i.Place.Carrier is null).Select((i, place) => new AddDetachImplement(vehicle.Id, i.Implement.Id) { At = place == 0 ? first : QueuePlace.AfterDirect });
}
