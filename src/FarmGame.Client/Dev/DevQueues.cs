using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Dev;

/// <summary>Gives the vehicles something to do, so that pictures and measurements show a busy farm.</summary>
public static class DevQueues
{
    /// <summary>
    /// Has every tractor attach an implement of its own, as far as there are enough, and queues for every vehicle the
    /// nearest fields it can work with that now, each field once.
    /// </summary>
    public static void Fill(FarmSimulation simulation, int fieldsEach)
    {
        if (fieldsEach == 0) return;
        var workers = new List<(Vehicle Vehicle, Implement Implement)>();
        var spare = new Queue<Implement>(simulation.Implements.Select(i => i.Implement));
        foreach (var vehicle in simulation.Vehicles)
        {
            if (vehicle.BuiltIn is { } builtIn) workers.Add((vehicle, builtIn));
            else if (spare.TryDequeue(out var implement))
            {
                Give(simulation, new AddAttachImplement(vehicle.Id, implement.Id));
                workers.Add((vehicle, implement));
            }
        }

        var free = simulation.Fields.ToList();
        for (var round = 0; round < fieldsEach; round++)
            foreach (var (vehicle, implement) in workers)
            {
                var at = vehicle.PoseAt(simulation.NowMs);
                if (free.Where(f => CanWork(simulation, implement, f)).MinBy(f => DistanceSquared(at, f.Pixels)) is not { } field) continue;
                free.Remove(field);
                Give(simulation, new AddFieldWork(vehicle.Id, field.Pixels.Field.Id, implement.Kind));
            }
    }

    private static void Give(FarmSimulation simulation, Command command)
    {
        if (simulation.Apply(command) is { } refusal) throw new InvalidOperationException($"{command} was refused: {refusal}");
    }

    private static bool CanWork(FarmSimulation simulation, Implement implement, FarmField field)
    {
        var counts = new int[Enum.GetValues<GroundCover>().Length];
        simulation.Ground.CountCovers(field.Pixels.Pixels, counts);
        return implement.WorksOn.Any(cover => counts[(int)cover] > 0);
    }

    private static double DistanceSquared(VehiclePose from, FieldPixels field)
    {
        double dx = (field.Pixels.Left + field.Pixels.Right) / 2.0 - from.XPx, dy = (field.Pixels.Top + field.Pixels.Bottom) / 2.0 - from.YPx;
        return dx * dx + dy * dy;
    }
}
