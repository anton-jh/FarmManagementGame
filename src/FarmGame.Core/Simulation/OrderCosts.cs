using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

/// <summary>What the player should know before giving an order that gets in the way of others.</summary>
public static class OrderCosts
{
    /// <summary>The places in a vehicle's queue of all that replacing it takes away. A single errand doesn't count, so that it can be corrected quickly.</summary>
    public static IReadOnlyList<int> Replacing(Vehicle vehicle) =>
        vehicle.Steps is [not (WorkField or SupportJob)] ? [] : Enumerable.Range(0, vehicle.Steps.Count).ToList();

    /// <summary>The places in a vehicle's queue of the work it can't do as planned without an implement.</summary>
    public static IReadOnlyList<int> Taking(Vehicle vehicle, ImplementId implement) =>
        Enumerable.Range(0, vehicle.Steps.Count).Where(i => Needs(vehicle.Steps[i], vehicle.MountedBefore(i), implement)).ToList();

    /// <summary>What is attached to the implement comes off with it.</summary>
    private static bool Needs(VehicleStep step, MountedImplements mounted, ImplementId implement)
    {
        var left = mounted.Without(implement);
        return step switch
        {
            WorkField work => mounted.Items.Any(i => i.Implement.Work is not null && !work.SwitchedOff.Contains(i.Implement.Id) && !left.Has(i.Implement.Id)),
            SupportJob => HasTrailer(mounted) && !HasTrailer(left),
            _ => false,
        };
    }

    private static bool HasTrailer(MountedImplements mounted) => mounted.Items.Any(i => i.Implement.Tank is not null);
}
