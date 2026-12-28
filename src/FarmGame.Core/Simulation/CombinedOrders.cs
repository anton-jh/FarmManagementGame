using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

/// <summary>Orders that take several steps (07, Queue and jobs).</summary>
public static class CombinedOrders
{
    /// <summary>Has a vehicle leave everything it will have attached by then in the farmyard.</summary>
    /// <param name="then">What it does right after that, if anything.</param>
    public static AddSteps DetachAll(Vehicle vehicle, QueuePlace at, StepCommand? then = null)
    {
        var steps = Detach(vehicle, vehicle.MountedBefore(at));
        return new AddSteps(vehicle.Id, (then is null ? steps : steps.Append(then)).ToValueList()) { At = at };
    }

    /// <summary>Makes a vehicle ready for anything: parked in the farmyard, without grain, implements or anything to do.</summary>
    public static AddSteps FreeUp(Vehicle vehicle)
    {
        // Emptying alone wouldn't bring it home without grain.
        var steps = new List<StepCommand> { new AddDriveToFarmyard(vehicle.Id) };
        if (vehicle.CanCarryGrain) steps.Add(new AddEmptyAtFarmyard(vehicle.Id));
        steps.AddRange(Detach(vehicle, vehicle.Mounted));
        return new AddSteps(vehicle.Id, steps.ToValueList()) { At = QueuePlace.Instead };
    }

    /// <summary>What is attached to another implement comes off with it.</summary>
    private static IEnumerable<StepCommand> Detach(Vehicle vehicle, MountedImplements mounted) =>
        mounted.Items.Where(i => i.Place.Carrier is null).Select(i => new AddDetachImplement(vehicle.Id, i.Implement.Id));
}
