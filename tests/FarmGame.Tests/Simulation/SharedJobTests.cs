using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using FarmGame.Tests.Saves;
using static FarmGame.Tests.Simulation.FarmSimulationTests;

namespace FarmGame.Tests.Simulation;

/// <summary>Several vehicles on one job at the same time (07, Working together).</summary>
public sealed class SharedJobTests
{
    private const long MinuteMs = 60_000, HourMs = 60 * MinuteMs;

    private static readonly FieldId Stubble = new(1);

    /// <summary>Four tractors with cultivators of different widths and speeds, and fields of stubble.</summary>
    private static FarmSimulation Farm(params (double WidthMetres, double SpeedKmPerHour)[] cultivators)
    {
        var implement = Config.ImplementTypes.First(t => t.Id.Value == "cultivator");
        return new FarmSimulation(Map(), Config with
        {
            StartCovers = ValueList.Of(GroundCover.Stubble),
            ImplementTypes = cultivators.Select((c, i) => implement with { Id = new ImplementTypeId($"c{i}"), Name = $"c{i}", Work = implement.Work! with { WorkingWidthMetres = c.WidthMetres, SpeedKmPerHour = c.SpeedKmPerHour } }).ToValueList(),
            Start = new FarmStart(cultivators.Select((_, i) => new StartVehicle(new VehicleTypeId("tractor"), [new StartAttached(new ImplementTypeId($"c{i}"), MountPoint.Hitch)])).ToValueList(), []),
        });
    }

    private static readonly (double, double)[] Four = [(6, 10), (3, 12), (7.5, 8), (4, 10)];

    private static void Do(FarmSimulation farm, Command command) => Assert.Null(farm.Apply(command));

    /// <summary>Adds everybody to one job, the first of them to a new one.</summary>
    private static void Share(FarmSimulation farm, FieldId field, int vehicles)
    {
        Do(farm, new AddJob(new VehicleId(1), field));
        for (var i = 2; i <= vehicles; i++) Do(farm, new JoinJob(new VehicleId(i), field, farm.Field(field)!.Jobs[0].Id));
    }

    private static long Finish(FarmSimulation farm, FieldId field, Action? each = null)
    {
        while (farm.Field(field)!.Jobs.Count > 0)
        {
            Assert.True(farm.NowMs < 200 * HourMs, "It never finished.");
            farm.AdvanceTo(farm.NowMs + MinuteMs);
            each?.Invoke();
        }
        return farm.NowMs;
    }

    private static long Count(FarmSimulation farm, FieldId field, GroundCover cover)
    {
        var counts = new int[Enum.GetValues<GroundCover>().Length];
        farm.Ground.CountCovers(farm.Field(field)!.Pixels.Pixels, counts);
        return counts[(int)cover];
    }

    private static void AssertNoGroundIsClaimedTwice(FarmField field)
    {
        var claimed = field.Passes.Select(p => p.Claimed).ToList();
        for (var a = 0; a < claimed.Count; a++)
        for (var b = 0; b < a; b++)
            Assert.True(claimed[a].AcrossTo <= claimed[b].AcrossFrom || claimed[b].AcrossTo <= claimed[a].AcrossFrom
                        || claimed[a].AlongTo <= claimed[b].AlongFrom || claimed[b].AlongTo <= claimed[a].AlongFrom);
        Assert.Equal(field.Passes.Count, field.Passes.Select(p => p.Vehicle).Distinct().Count());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void Vehicles_of_different_widths_do_a_job_together(int vehicles)
    {
        var farm = Farm(Four);
        Share(farm, Stubble, vehicles);
        var field = farm.Field(Stubble)!;
        var most = 0;
        var job = field.Jobs[0];
        Finish(farm, Stubble, () =>
        {
            AssertNoGroundIsClaimedTwice(field);
            most = Math.Max(most, farm.Vehicles.Count(v => v.Activity is Working));
            // What is worked once is cultivated, so the share is right only if no pixel counts twice.
            if (field.Jobs.Count > 0) Assert.Equal((double)Count(farm, Stubble, GroundCover.Cultivated) / field.Pixels.Pixels.PixelCount, job.WorkedShareAt(farm.NowMs), 12);
        });
        Assert.Equal(vehicles, most);
        Assert.Equal(field.Pixels.Pixels.PixelCount, Count(farm, Stubble, GroundCover.Cultivated));
        Assert.Equal(1, job.WorkedShareAt(farm.NowMs));
        Assert.All(farm.Vehicles, v => Assert.Empty(v.Steps));
    }

    [Fact]
    public void Vehicles_can_join_and_leave_midway()
    {
        for (var seed = 0; seed < 12; seed++)
        {
            var random = new Random(seed);
            var farm = Farm(Four);
            Share(farm, Stubble, 2);
            var field = farm.Field(Stubble)!;
            var job = field.Jobs[0];
            for (var change = 0; change < 25 && field.Jobs.Count > 0; change++)
            {
                farm.AdvanceTo(farm.NowMs + random.NextInt64(1, 6 * MinuteMs));
                if (field.Jobs.Count == 0) break;
                var vehicle = farm.Vehicles[random.Next(4)];
                if (vehicle.Steps.Count == 0) Do(farm, new JoinJob(vehicle.Id, Stubble, job.Id));
                else if (farm.Vehicles.Count(v => v.Steps.Count > 0) > 1) Do(farm, new RemoveStep(vehicle.Id, vehicle.Steps[0].Id));
                AssertNoGroundIsClaimedTwice(field);
                Assert.Equal((double)Count(farm, Stubble, GroundCover.Cultivated) / field.Pixels.Pixels.PixelCount, job.WorkedShareAt(farm.NowMs), 12);
            }
            // Whoever is left may have gone on when everything was claimed.
            if (field.Jobs.Count > 0 && farm.AbandonedJobs().Any()) Do(farm, new JoinJob(new VehicleId(1), Stubble, job.Id));
            Finish(farm, Stubble);
            Assert.Equal(field.Pixels.Pixels.PixelCount, Count(farm, Stubble, GroundCover.Cultivated));
        }
    }

    [Fact]
    public void Two_equal_vehicles_need_clearly_less_time_than_one()
    {
        var one = Farm((6, 10), (6, 10));
        Share(one, Stubble, 1);
        var two = Farm((6, 10), (6, 10));
        Share(two, Stubble, 2);
        Assert.InRange((double)Finish(two, Stubble) / Finish(one, Stubble), 0.45, 0.65);
    }

    [Fact]
    public void Ground_is_claimed_on_arrival_so_whoever_comes_first_starts()
    {
        var farm = Farm(Four);
        Share(farm, new FieldId(4), 1);
        farm.AdvanceTo(20_000);
        Assert.IsType<Driving>(farm.Vehicles[0].Activity);
        Assert.False(farm.Field(new FieldId(4))!.Jobs[0].IsStarted);
        while (!farm.Field(new FieldId(4))!.Jobs[0].IsStarted) farm.AdvanceTo(farm.NowMs + 1000);
        Assert.Equal(20, farm.Vehicles[0].PoseAt(farm.NowMs).YPx, 0);
    }

    [Fact]
    public void A_vehicle_that_finds_everything_claimed_goes_on_to_its_next_step()
    {
        var farm = Farm(Four);
        Share(farm, Stubble, 4);
        Share(farm, new FieldId(2), 4);
        var wentOn = false;
        Finish(farm, Stubble, () => wentOn |= farm.Field(Stubble)!.Passes.Count is > 0 and < 4 && farm.Vehicles.Any(v => v.Steps is [WorkField { Field.Value: 2 }]));
        Assert.True(wentOn);
    }

    [Fact]
    public void The_next_job_starts_only_when_every_strip_of_the_one_before_is_done()
    {
        var farm = Farm(Four);
        Share(farm, Stubble, 3);
        Do(farm, new AddJob(new VehicleId(4), Stubble));
        var field = farm.Field(Stubble)!;
        var first = field.Jobs[0].Id;
        while (field.Jobs.Count == 2)
        {
            farm.AdvanceTo(farm.NowMs + 1000);
            if (field.Jobs[0].Id == first) Assert.DoesNotContain(field.Passes, p => p.Vehicle.Value == 4);
        }
        Assert.Equal(field.Pixels.Pixels.PixelCount, Count(farm, Stubble, GroundCover.Cultivated));
        while (farm.Vehicles[3].Activity is not Working) farm.AdvanceTo(farm.NowMs + 1000);
    }

    [Fact]
    public void Ground_given_back_with_nobody_left_stays_in_the_job()
    {
        var farm = Farm((6, 10), (6, 10));
        Share(farm, Stubble, 2);
        var field = farm.Field(Stubble)!;
        while (farm.Vehicles.Count(v => v.Steps.Count > 0) == 2) farm.AdvanceTo(farm.NowMs + 1000);
        Assert.Empty(farm.AbandonedJobs());

        // The other vehicle had no ground left to claim and is gone, so nobody finishes this strip.
        var last = farm.Vehicles.Single(v => v.Steps.Count > 0);
        Do(farm, new RemoveStep(last.Id, last.Steps[0].Id));
        Assert.Equal([field.Jobs[0]], farm.AbandonedJobs());
        farm.AdvanceTo(farm.NowMs + 24 * HourMs);
        Assert.InRange(field.Jobs[0].WorkedShareAt(farm.NowMs), 0.5, 0.9999);

        Do(farm, new JoinJob(last.Id, Stubble, field.Jobs[0].Id));
        Assert.Empty(farm.AbandonedJobs());
        Finish(farm, Stubble);
        Assert.Equal(field.Pixels.Pixels.PixelCount, Count(farm, Stubble, GroundCover.Cultivated));
    }

    /// <summary>Everybody on two fields, one of them leaving and coming back, others waiting for jobs and times.</summary>
    private static readonly (long AtMs, Command Command)[] Game =
    [
        (0, new AddJob(new VehicleId(1), new FieldId(1))),
        (0, new JoinJob(new VehicleId(2), new FieldId(1), new JobId(1))),
        (0, new JoinJob(new VehicleId(3), new FieldId(1), new JobId(1))),
        (0, new AddJob(new VehicleId(3), new FieldId(2))),
        (0, new AddWaitForJob(new VehicleId(4), new FieldId(1), new JobId(1))),
        (0, new JoinJob(new VehicleId(4), new FieldId(2), new JobId(2))),
        (0, new AddWaitUntil(new VehicleId(1), 3 * HourMs + 17)),
        (0, new JoinJob(new VehicleId(1), new FieldId(2), new JobId(2))),
        (534_567, new RemoveStep(new VehicleId(2), new StepId(2))),
        (700_001, new JoinJob(new VehicleId(2), new FieldId(1), new JobId(1))),
    ];

    private static FarmSimulation Play(long endMs, Func<long> step, IEnumerable<(long, Command)> commands)
    {
        var farm = Farm(Four);
        foreach (var (atMs, command) in commands.Append((endMs, null!)))
        {
            while (farm.NowMs < Math.Min(atMs, endMs)) farm.AdvanceTo(Math.Min(Math.Min(atMs, endMs), farm.NowMs + step()));
            if (atMs < endMs) Do(farm, command);
        }
        return farm;
    }

    [Fact]
    public void Speed_and_replays_dont_change_the_result()
    {
        foreach (var end in new[] { 600_000, 2 * HourMs, 12 * HourMs })
        {
            var once = Play(end, () => end, Game);
            var random = new Random(3);
            foreach (var step in new Func<long>[] { () => 1000, () => 60_000, () => 1_440_000, () => random.NextInt64(1, HourMs) })
                Assert.Equal(once.StateHash(), Play(end, step, Game).StateHash());
            Assert.Equal(once.StateHash(), Play(end, () => 60_000, once.Commands.Select(c => (c.AtMs, c.Command))).StateHash());
        }
        Assert.All(Play(12 * HourMs, () => HourMs, Game).Fields.Take(2), f => Assert.Empty(f.Jobs));
    }

    [Theory]
    [InlineData(100_000)]
    [InlineData(600_000)]
    [InlineData(2 * HourMs)]
    public void A_copy_and_a_reloaded_save_go_on_the_same_way(long atMs)
    {
        var farm = Play(atMs, () => atMs, Game);
        var before = farm.StateHash();
        var copy = farm.Copy();
        var reloaded = SaveTestFarms.Reloaded(Map(), farm);
        Assert.Equal(before, copy.StateHash());
        copy.AdvanceTo(12 * HourMs);
        Assert.Equal(before, farm.StateHash());
        farm.AdvanceTo(12 * HourMs);
        Assert.Equal(farm.StateHash(), copy.StateHash());
        reloaded.AdvanceTo(12 * HourMs);
        Assert.Equal(farm.StateHash(), reloaded.StateHash());
    }

    [Fact]
    public void What_happens_is_what_was_forecast()
    {
        var farm = Play(750_000, () => 60_000, Game);
        var forecast = Forecast.Run(farm.Copy());
        Assert.Contains(forecast.Of(new VehicleId(4)), e => e is { Kind: ForecastKind.Wait, Reason: WaitReason.JobNotDone, EndMs: not null });
        Assert.Contains(forecast.Of(new VehicleId(1)), e => e is { Kind: ForecastKind.Wait, Reason: WaitReason.NotTimeYet, EndMs: 3 * HourMs + 17 });
        foreach (var (vehicle, entry) in farm.Vehicles.SelectMany(v => forecast.Of(v.Id).Select(e => (v, e))).OrderBy(p => p.e.EndMs))
        {
            Assert.NotNull(entry.EndMs);
            if (entry.EndMs - 1 < farm.NowMs) continue;
            farm.AdvanceTo(entry.EndMs.Value - 1);
            Assert.Equal(entry.Step, vehicle.Activity.Step);
            Assert.Equal(entry.Kind, vehicle.Activity switch { Driving => ForecastKind.Drive, Working => ForecastKind.Work, ChangingImplement => ForecastKind.ChangeImplement, _ => ForecastKind.Wait });
        }
        farm.AdvanceTo(farm.NowMs + 1);
        Assert.All(farm.Vehicles, v => Assert.Empty(v.Steps));
    }
}
