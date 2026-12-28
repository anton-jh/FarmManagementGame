using System.Diagnostics;
using System.Globalization;
using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Bench;

/// <summary>A farm with the prototype's vehicles and implements several times over, all with full queues.</summary>
/// <param name="Copies">How many of each vehicle and implement there are.</param>
/// <param name="VehiclesPerJob">How many vehicles of the same kind share each job.</param>
/// <param name="JobsPerField">How many jobs follow each other on a field, if the vehicles can work the ground again.</param>
/// <param name="HasSupport">Whether tractors take the trailers and support the combines.</param>
internal sealed record BusyFarm(int Copies, int VehiclesPerJob, int JobsPerField = 1, bool HasSupport = false)
{
    private const int JobsEach = 12;
    private const double Hours = 12;
    private const long HourMs = 3_600_000;

    /// <summary>What one frame advances at 60 frames per second and the highest speed, 1 day per second.</summary>
    private const long FrameMs = 24 * HourMs / 60;

    public string Measure(CheckedMap map, PrototypeConfig config)
    {
        var farm = new FarmSimulation(map, Multiply(config));
        FillQueues(farm);

        var copy = farm.Copy();
        var forecast = Stopwatch.StartNew();
        Forecast.Run(copy);
        forecast.Stop();

        double totalMs = 0, longestMs = 0, working = 0;
        var frames = 0;
        for (; farm.NowMs < Hours * HourMs; frames++)
        {
            var frame = Stopwatch.StartNew();
            farm.AdvanceTo(farm.NowMs + FrameMs);
            var ms = frame.Elapsed.TotalMilliseconds;
            totalMs += ms;
            longestMs = Math.Max(longestMs, ms);
            working += farm.Vehicles.Count(v => v.Activity is Working);
        }
        return string.Create(CultureInfo.InvariantCulture,
            $"{farm.Vehicles.Count,3} vehicles, {VehiclesPerJob} on each job, up to {JobsPerField} jobs in a row on a field{(HasSupport ? ", with support" : "")}: {Hours} in-game hours {totalMs:0} ms, longest frame {longestMs:0} ms, forecast {forecast.Elapsed.TotalMilliseconds:0} ms ({working / frames:0.0} vehicles working on average)");
    }

    private PrototypeConfig Multiply(PrototypeConfig config)
    {
        static ImplementId IdOf(ImplementId id, int copy) => new($"{id}-{copy}");
        var copies = Enumerable.Range(1, Copies).ToList();
        return config with
        {
            Implements = copies.SelectMany(c => config.Implements.Select(i => i with { Id = IdOf(i.Id, c), Name = $"{i.Name}-{c}" })).ToValueList(),
            Vehicles = copies.SelectMany(c => config.Vehicles.Select(v => v with
            {
                Name = $"{v.Name}-{c}",
                Attached = v.Attached?.Select(a => a with { Implement = IdOf(a.Implement, c) }).ToValueList(),
            })).ToValueList(),
        };
    }

    /// <summary>
    /// Gives every vehicle without an implement one, and every group the largest fields it can work now, even if that
    /// destroys a crop, so that they stay busy.
    /// </summary>
    private void FillQueues(FarmSimulation farm)
    {
        var spare = farm.Implements.Select(i => i.Implement).Where(i => (i.Work is not null || HasSupport) && farm.HolderOf(i.Id) is null).OrderBy(i => i.Work is not null).ToList();
        foreach (var vehicle in farm.Vehicles.Where(v => v.Mounted.Items.Count == 0))
        {
            var implement = spare.First(i => vehicle.Mounted.PlacesFor(i).Any());
            spare.Remove(implement);
            Give(farm, new AddAttachImplement(vehicle.Id, implement.Id, vehicle.Mounted.PlacesFor(implement).First()));
        }

        // The first implements that fit go to the first vehicles, so vehicles are grouped by the kind they got.
        var groups = farm.Vehicles.Where(v => !HasTrailer(v)).GroupBy(v => ImplementsOf(v).Name).SelectMany(g => g.Chunk(VehiclesPerJob * JobsPerField)).ToList();
        var free = farm.Fields.OrderByDescending(f => f.Pixels.Pixels.PixelCount).ToList();
        var counts = new int[Enum.GetValues<GroundCover>().Length];
        for (var job = 0; job < JobsEach; job++)
            foreach (var group in groups)
            {
                var implements = ImplementsOf(group[0]).Working;
                var field = free.Find(f =>
                {
                    farm.Ground.CountCovers(f.Pixels.Pixels, counts);
                    return implements.CanWork(counts);
                });
                if (field is null) continue;
                free.Remove(field);
                var left = new int[counts.Length];
                for (var cover = 0; cover < counts.Length; cover++) left[(int)implements.Leaves[cover]] += counts[cover];
                var canFollow = implements.CanWork(left);
                for (var i = 0; i < group.Length; i++)
                {
                    var startsJob = i == 0 || canFollow && i % VehiclesPerJob == 0;
                    Give(farm, startsJob
                        ? new AddJob(group[i].Id, field.Pixels.Field.Id, JobStart.Following)
                        : new JoinJob(group[i].Id, field.Pixels.Field.Id, field.Jobs[^1].Id));
                }
            }

        // The combines' groups share out the tractors with trailers.
        var harvests = groups.Where(g => g[0].Tank is not null).ToList();
        foreach (var (i, tractor) in farm.Vehicles.Where(HasTrailer).Index())
            foreach (var work in harvests[i % harvests.Count][0].Steps.OfType<WorkField>().ToList())
                Give(farm, new AddSupportJob(tractor.Id, work.Field, work.Job));

        static bool HasTrailer(Vehicle vehicle) => vehicle.MountedBefore(vehicle.Steps.Count).Items.Any(i => i.Implement.Tank is not null);
    }

    private static (string Name, WorkingImplements Working) ImplementsOf(Vehicle vehicle)
    {
        var implements = vehicle.MountedBefore(vehicle.Steps.Count).Items.Select(i => i.Implement).ToList();
        return (string.Join(" + ", implements.Select(i => i.Name[..i.Name.LastIndexOf('-')])), new WorkingImplements(implements));
    }

    private static void Give(FarmSimulation farm, Command command)
    {
        if (farm.Apply(command) is { } refusal) throw new InvalidOperationException($"{command} was refused: {refusal}");
    }
}
