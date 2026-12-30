using System.Diagnostics;
using System.Globalization;
using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

namespace FarmGame.Bench;

/// <summary>A farm with several times the same vehicles and implements, all with full queues.</summary>
/// <param name="Copies">How many times the farm has two combines, three tractors and their implements.</param>
/// <param name="VehiclesPerJob">How many vehicles of the same kind share each job.</param>
/// <param name="JobsPerField">How many jobs follow each other on a field, if the vehicles can work the ground again.</param>
/// <param name="HasSupport">Whether tractors take the trailers and support the combines.</param>
/// <param name="HasChasers">Whether other vehicles that can follow a harvest do that first.</param>
internal sealed record BusyFarm(int Copies, int VehiclesPerJob, int JobsPerField = 1, bool HasSupport = false, bool HasChasers = false)
{
    private const int JobsEach = 12;
    private const double Hours = 12;
    private const int CopiesMeasured = 40;
    private const long HourMs = 3_600_000;

    /// <summary>What one frame advances at 60 frames per second and the highest speed, 1 day per second.</summary>
    private const long FrameMs = 24 * HourMs / 60;

    /// <summary>The farm in the middle of the day.</summary>
    public FarmSimulation AtWork(CheckedMap map, PrototypeConfig config)
    {
        var farm = new FarmSimulation(map, Enlarge(config));
        FillQueues(farm);
        farm.AdvanceTo((long)(Hours / 2 * HourMs));
        return farm;
    }

    public string Measure(CheckedMap map, PrototypeConfig config)
    {
        var farm = new FarmSimulation(map, Enlarge(config));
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
        // Every order the player gives makes one.
        var copies = Stopwatch.StartNew();
        for (var i = 0; i < CopiesMeasured; i++) farm.Copy();
        var copyMs = copies.Elapsed.TotalMilliseconds / CopiesMeasured;
        return string.Create(CultureInfo.InvariantCulture,
            $"{farm.Vehicles.Count,3} vehicles, {VehiclesPerJob} on each job, up to {JobsPerField} jobs in a row on a field{(HasSupport ? ", with support" : "")}{(HasChasers ? ", others right behind the harvests" : "")}: {Hours} in-game hours {totalMs:0} ms, longest frame {longestMs:0} ms, forecast {forecast.Elapsed.TotalMilliseconds:0} ms, copy {copyMs:0.0} ms ({working / frames:0.0} vehicles working on average)");
    }

    /// <summary>Two combines and three tractors with enough implements for them, as many times as there are copies.</summary>
    public PrototypeConfig Enlarge(PrototypeConfig config)
    {
        var combine = new StartVehicle(new("combine"), [new StartAttached(new("header"), MountPoint.Header)]);
        var tractor = new StartVehicle(new("tractor"));
        ValueList<StartVehicle> vehicles = [combine, combine, tractor, tractor, tractor];
        ValueList<ImplementTypeId> implements = [new("cultivator"), new("cultivator"), new("drill"), new("harrow"), new("frontCultivator"), new("trailer"), new("trailer")];
        return config with
        {
            Start = new FarmStart(Enumerable.Repeat(vehicles, Copies).SelectMany(v => v).ToValueList(), Enumerable.Repeat(implements, Copies).SelectMany(i => i).ToValueList()),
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
        var harvests = groups.Where(g => g[0].Tank is not null).ToList();
        var counts = new int[Enum.GetValues<GroundCover>().Length];
        var harvested = new Queue<FarmField>();
        for (var job = 0; job < JobsEach; job++)
            foreach (var group in HasChasers ? harvests.Concat(groups.Except(harvests)) : groups)
            {
                var implements = ImplementsOf(group[0]).Working;
                if (HasChasers && !harvests.Contains(group) && CanWorkStubble(implements) && harvested.TryDequeue(out var behind))
                {
                    Give(farm, new AddJob(group[0].Id, behind.Pixels.Field.Id, JobStart.Following));
                    foreach (var other in group.Skip(1)) Give(farm, new JoinJob(other.Id, behind.Pixels.Field.Id, behind.Jobs[^1].Id));
                    continue;
                }
                var field = free.Find(f =>
                {
                    farm.Ground.CountCovers(f.Pixels.Pixels, counts);
                    return implements.CanWork(counts);
                });
                if (field is null) continue;
                free.Remove(field);
                if (harvests.Contains(group)) harvested.Enqueue(field);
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
        foreach (var (i, tractor) in farm.Vehicles.Where(HasTrailer).Index())
            foreach (var work in harvests[i % harvests.Count][0].Steps.OfType<WorkField>().ToList())
                Give(farm, new AddSupportJob(tractor.Id, work.Field, work.Job));

        static bool CanWorkStubble(WorkingImplements implements)
        {
            var stubble = new int[Enum.GetValues<GroundCover>().Length];
            stubble[(int)GroundCover.Stubble] = 1;
            return implements.CanWork(stubble);
        }

        static bool HasTrailer(Vehicle vehicle) => vehicle.MountedBefore(vehicle.Steps.Count).Items.Any(i => i.Implement.Tank is not null);
    }

    private static (string Name, WorkingImplements Working) ImplementsOf(Vehicle vehicle)
    {
        var implements = vehicle.MountedBefore(vehicle.Steps.Count).Items.Select(i => i.Implement).ToList();
        return (string.Join(" + ", implements.Select(i => i.Type.Name)), new WorkingImplements(implements));
    }

    private static void Give(FarmSimulation farm, Command command)
    {
        if (farm.Apply(command) is { } refusal) throw new InvalidOperationException($"{command} was refused: {refusal}");
    }
}
