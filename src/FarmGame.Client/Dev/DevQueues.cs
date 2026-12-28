using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Dev;

/// <summary>Gives the vehicles something to do, so that pictures and measurements show a busy farm.</summary>
public static class DevQueues
{
    /// <summary>
    /// Has every vehicle without an implement attach one, as far as there are enough, and queues for every vehicle the
    /// nearest fields it can work with that now, each field once. Vehicles with a tank empty it after each field.
    /// </summary>
    public static void Fill(FarmSimulation simulation, int fieldsEach)
    {
        if (fieldsEach == 0) return;
        var workers = new List<(Vehicle Vehicle, WorkingImplements Implements)>();
        var spare = simulation.Implements.Select(i => i.Implement).Where(i => i.Work is not null && simulation.HolderOf(i.Id) is null).ToList();
        foreach (var vehicle in simulation.Vehicles)
        {
            if (vehicle.Mounted.Items.Count == 0 && spare.Find(i => vehicle.Mounted.PlacesFor(i).Any()) is { } implement)
            {
                spare.Remove(implement);
                Give(simulation, new AddAttachImplement(vehicle.Id, implement.Id, vehicle.Mounted.PlacesFor(implement).First()));
            }
            var items = vehicle.MountedBefore(vehicle.Steps.Count).Items;
            if (items.Count > 0) workers.Add((vehicle, new WorkingImplements(items.Select(i => i.Implement).ToList())));
        }

        var free = simulation.Fields.ToList();
        for (var round = 0; round < fieldsEach; round++)
            foreach (var (vehicle, implements) in workers)
            {
                var at = vehicle.PoseAt(simulation.NowMs);
                if (free.Where(f => CanWork(simulation, implements, f)).MinBy(f => DistanceSquared(at, f.Pixels)) is not { } field) continue;
                free.Remove(field);
                Give(simulation, new AddJob(vehicle.Id, field.Pixels.Field.Id));
                if (vehicle.Tank is not null) Give(simulation, new AddEmptyAtFarmyard(vehicle.Id));
            }
    }

    private static void Give(FarmSimulation simulation, Command command)
    {
        if (simulation.Apply(command) is { } refusal) throw new InvalidOperationException($"{command} was refused: {refusal}");
    }

    private static bool CanWork(FarmSimulation simulation, WorkingImplements implements, FarmField field)
    {
        var counts = new int[Enum.GetValues<GroundCover>().Length];
        simulation.Ground.CountCovers(field.Pixels.Pixels, counts);
        return implements.CanWork(counts) && implements.WarningFor(counts) is null;
    }

    private static double DistanceSquared(VehiclePose from, FieldPixels field)
    {
        double dx = (field.Pixels.Left + field.Pixels.Right) / 2.0 - from.XPx, dy = (field.Pixels.Top + field.Pixels.Bottom) / 2.0 - from.YPx;
        return dx * dx + dy * dy;
    }
}
