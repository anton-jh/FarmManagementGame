using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Dev;

/// <summary>Gives the vehicles something to do, so that pictures and measurements show a busy farm.</summary>
public static class DevQueues
{
    /// <summary>Queues for every vehicle the nearest fields its implement can work now, each field once.</summary>
    public static void Fill(FarmSimulation simulation, int fieldsEach)
    {
        var free = simulation.Fields.ToList();
        for (var round = 0; round < fieldsEach; round++)
            foreach (var vehicle in simulation.Vehicles)
            {
                var at = vehicle.PoseAt(simulation.NowMs);
                if (free.Where(f => CanWork(simulation, vehicle, f)).MinBy(f => DistanceSquared(at, f.Pixels)) is not { } field) continue;
                free.Remove(field);
                if (simulation.Apply(new AddFieldWork(vehicle.Id, field.Pixels.Field.Id)) is { } refusal)
                    throw new InvalidOperationException($"{vehicle.Name} can't be given {field}: {refusal}");
            }
    }

    private static bool CanWork(FarmSimulation simulation, Vehicle vehicle, FarmField field)
    {
        var counts = new int[Enum.GetValues<GroundCover>().Length];
        simulation.Ground.CountCovers(field.Pixels.Pixels, counts);
        return vehicle.Implement.WorksOn.Any(cover => counts[(int)cover] > 0);
    }

    private static double DistanceSquared(VehiclePose from, FieldPixels field)
    {
        double dx = (field.Pixels.Left + field.Pixels.Right) / 2.0 - from.XPx, dy = (field.Pixels.Top + field.Pixels.Bottom) / 2.0 - from.YPx;
        return dx * dx + dy * dy;
    }
}
