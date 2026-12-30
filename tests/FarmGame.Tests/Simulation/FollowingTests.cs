using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using FarmGame.Tests.Saves;
using static FarmGame.Tests.Simulation.FarmSimulationTests;

namespace FarmGame.Tests.Simulation;

/// <summary>Jobs that follow the job before them over the same field (07, Following).</summary>
public sealed class FollowingTests
{
    private const long MinuteMs = 60_000, HourMs = 60 * MinuteMs;

    private static readonly FieldId Field = new(1);
    private static readonly VehicleId T1 = new(1), T2 = new(2), T3 = new(3), T4 = new(4);

    /// <summary>What a tractor works with. The slowest speed is half the speed.</summary>
    private sealed record Tool(double WidthMetres, double SpeedKmPerHour, GroundCover Leaves, params GroundCover[] WorksOn);

    /// <summary>Works any ground.</summary>
    private static Tool Cultivator(double widthMetres = 6, double speedKmPerHour = 10) =>
        new(widthMetres, speedKmPerHour, GroundCover.Cultivated, GroundCover.Stubble, GroundCover.Cultivated, GroundCover.Drilled, GroundCover.YoungCrop, GroundCover.RipeCrop);

    /// <summary>Works only cultivated ground, so it can't work a strip that the job before hasn't finished.</summary>
    private static Tool Drill(double widthMetres = 6, double speedKmPerHour = 10) => new(widthMetres, speedKmPerHour, GroundCover.Drilled, GroundCover.Cultivated);

    /// <summary>Works only drilled ground.</summary>
    private static Tool Marker(double widthMetres = 6, double speedKmPerHour = 10) => new(widthMetres, speedKmPerHour, GroundCover.YoungCrop, GroundCover.Drilled);

    /// <summary>A tractor for each tool, and fields of stubble where nothing grows.</summary>
    private static FarmSimulation Farm(params Tool[] tools)
    {
        var implement = Config.ImplementTypes.First(t => t.Id.Value == "cultivator");
        return new FarmSimulation(Map(), Config with
        {
            StartCovers = ValueList.Of(GroundCover.Stubble),
            Growth = ValueList<GrowthRule>.Empty,
            ImplementTypes = tools.Select((t, i) => implement with
            {
                Id = new ImplementTypeId($"t{i}"), Name = $"t{i}",
                Work = implement.Work! with
                {
                    WorkingWidthMetres = t.WidthMetres, SpeedKmPerHour = t.SpeedKmPerHour, MinSpeedKmPerHour = t.SpeedKmPerHour / 2, WorksOn = t.WorksOn.ToValueList(), Leaves = t.Leaves,
                },
            }).ToValueList(),
            Start = new FarmStart(tools.Select((_, i) => new StartVehicle(new VehicleTypeId("tractor"), [new StartAttached(new ImplementTypeId($"t{i}"), MountPoint.Hitch)])).ToValueList(), []),
        });
    }

    private static void Do(FarmSimulation farm, Command command) => Assert.Null(farm.Apply(command));

    private static void AdvanceUntil(FarmSimulation farm, Func<bool> isSo, Action? each = null)
    {
        while (!isSo())
        {
            Assert.True(farm.NowMs < 100 * HourMs, "It never happened.");
            farm.AdvanceTo(farm.NowMs + 5000);
            each?.Invoke();
        }
    }

    private static int Count(FarmSimulation farm, GroundCover cover)
    {
        var counts = new int[Enum.GetValues<GroundCover>().Length];
        farm.Ground.CountCovers(farm.Field(Field)!.Pixels.Pixels, counts);
        return counts[(int)cover];
    }

    private static long PixelCount(FarmSimulation farm) => farm.Field(Field)!.Pixels.Pixels.PixelCount;

    /// <summary>Every claimed strip belongs to one vehicle across all jobs, and lies on ground the job before has finished.</summary>
    private static void AssertClaimsAreSound(FarmField field)
    {
        foreach (var pass in field.Passes)
        {
            if (field.JobBefore(pass.Job) is { } before) Assert.True(pass.Claimed.AcrossTo <= before.FinishedTo);
            foreach (var other in field.Passes)
                Assert.True(other == pass || pass.IsStripFinished || other.IsStripFinished || pass.Claimed.AcrossTo <= other.Claimed.AcrossFrom || other.Claimed.AcrossTo <= pass.Claimed.AcrossFrom
                            || pass.Claimed.AlongTo <= other.Claimed.AlongFrom || other.Claimed.AlongTo <= pass.Claimed.AlongFrom);
        }
    }

    [Theory]
    [InlineData(6, 10, 6, 10)]
    [InlineData(3, 10, 9, 12)]
    [InlineData(9, 6, 4, 12)]
    [InlineData(7.5, 8, 6, 8)]
    public void The_later_job_works_right_behind_the_earlier_one(double width1, double speed1, double width2, double speed2)
    {
        var farm = Farm(Cultivator(width1, speed1), Drill(width2, speed2));
        Do(farm, new AddJob(T1, Field));
        Do(farm, new AddJob(T2, Field, JobStart.Following));
        var field = farm.Field(Field)!;
        var workedTogether = false;
        AdvanceUntil(farm, () => field.Jobs.Count == 0, () =>
        {
            AssertClaimsAreSound(field);
            workedTogether |= farm.Vehicles.All(v => v.Activity is Working);
        });
        Assert.True(workedTogether);
        // The drill turns only cultivated ground into drilled ground, so it never went first anywhere.
        Assert.Equal(PixelCount(farm), Count(farm, GroundCover.Drilled));
    }

    [Fact]
    public void Several_vehicles_on_three_jobs_follow_each_other()
    {
        var farm = Farm(Cultivator(6), Cultivator(4, 12), Drill(3, 12), Drill(9, 7), Marker(5), Marker(7.5, 12));
        Do(farm, new AddJob(T1, Field));
        Do(farm, new JoinJob(T2, Field, new JobId(1)));
        Do(farm, new AddJob(T3, Field, JobStart.Following));
        Do(farm, new JoinJob(T4, Field, new JobId(2)));
        Do(farm, new AddJob(new VehicleId(5), Field, JobStart.Following));
        Do(farm, new JoinJob(new VehicleId(6), Field, new JobId(3)));
        var field = farm.Field(Field)!;
        var most = 0;
        AdvanceUntil(farm, () => field.Jobs.Count == 0, () =>
        {
            AssertClaimsAreSound(field);
            most = Math.Max(most, field.Passes.Select(p => p.Job).Distinct().Count());
        });
        Assert.Equal(3, most);
        Assert.Equal(PixelCount(farm), Count(farm, GroundCover.YoungCrop));
        Assert.All(farm.Vehicles, v => Assert.Empty(v.Steps));
    }

    [Fact]
    public void The_first_strip_is_claimed_as_soon_as_its_width_is_finished()
    {
        var farm = Farm(Cultivator(), Drill());
        Do(farm, new AddJob(T1, Field));
        Do(farm, new AddJob(T2, Field, JobStart.Following));
        var follower = farm.Vehicles[1];
        AdvanceUntil(farm, () => farm.Field(Field)!.Passes.Count > 0 && follower.Activity is Standing);
        var firstEndMs = farm.Field(Field)!.Passes[0].StripEndMs!.Value;
        farm.AdvanceTo(firstEndMs - 1);
        // Until then it waits by the road.
        Assert.Equal(WaitReason.OtherWorkFirst, Assert.IsType<Standing>(follower.Activity).Reason);
        Assert.Null(follower.Activity.Pass);
        Assert.Equal(20, follower.PoseAt(farm.NowMs).YPx);
        farm.AdvanceTo(firstEndMs);
        Assert.IsType<Driving>(follower.Activity);
        Assert.NotNull(follower.Activity.Pass);
    }

    [Fact]
    public void Faster_followers_slow_down_instead_of_stopping()
    {
        var farm = Farm(Cultivator(6, 8), Drill(6, 12), Marker(6, 13));
        Do(farm, new AddJob(T1, Field));
        Do(farm, new AddJob(T2, Field, JobStart.Following));
        Do(farm, new AddJob(T3, Field, JobStart.Following));
        var slowest = new Dictionary<VehicleId, double>();
        AdvanceUntil(farm, () => farm.Field(Field)!.Jobs.Count == 0, () =>
        {
            foreach (var vehicle in farm.Vehicles)
            {
                Assert.False(vehicle.Activity is Standing { Pass: not null });
                if (vehicle.Activity.Pass is { } pass) slowest[vehicle.Id] = Math.Min(slowest.GetValueOrDefault(vehicle.Id, double.MaxValue), pass.SpeedKmPerHour);
            }
        });
        Assert.Equal(8, slowest[T1], 6);
        Assert.InRange(slowest[T2], 6, 9);
        Assert.InRange(slowest[T3], 6.5, 9);
    }

    [Fact]
    public void A_much_faster_follower_works_at_its_slowest_and_waits_on_the_field()
    {
        var farm = Farm(Cultivator(3, 5), Drill(6, 12));
        Do(farm, new AddJob(T1, Field));
        Do(farm, new AddJob(T2, Field, JobStart.Following));
        var follower = farm.Vehicles[1];
        AdvanceUntil(farm, () => follower.Activity is Standing { Pass: not null });
        Assert.Equal(6, follower.Activity.Pass!.SpeedKmPerHour, 6);
        Assert.Equal(WaitReason.OtherWorkFirst, ((Standing)follower.Activity).Reason);
        var pose = follower.PoseAt(farm.NowMs);
        Assert.True(pose.YPx is > 200 or < 40 && !pose.IsWorking);

        // It goes on by itself, and at full speed once nothing is left to wait for.
        AdvanceUntil(farm, () => farm.Field(Field)!.Jobs.Count == 1);
        Assert.Equal(12, Assert.IsType<Working>(follower.Activity).Pass!.SpeedKmPerHour, 6);
        AdvanceUntil(farm, () => farm.Field(Field)!.Jobs.Count == 0);
        Assert.Equal(PixelCount(farm), Count(farm, GroundCover.Drilled));
    }

    [Fact]
    public void Following_is_done_sooner_than_waiting_for_the_job_before()
    {
        long Finish(JobStart start)
        {
            var farm = Farm(Cultivator(), Drill());
            Do(farm, new AddJob(T1, Field));
            Do(farm, new AddJob(T2, Field, start));
            AdvanceUntil(farm, () => farm.Field(Field)!.Jobs.Count == 0);
            return farm.NowMs;
        }
        Assert.InRange((double)Finish(JobStart.Following) / Finish(JobStart.AfterEarlier), 0.4, 0.65);
    }

    [Fact]
    public void A_job_that_waits_doesnt_start_early_even_if_the_next_one_follows_it()
    {
        var farm = Farm(Cultivator(), Drill(), Marker());
        Do(farm, new AddJob(T1, Field));
        Do(farm, new AddJob(T2, Field));
        Do(farm, new AddJob(T3, Field, JobStart.Following));
        var field = farm.Field(Field)!;
        AdvanceUntil(farm, () => field.Jobs.Count == 2, () => Assert.True(field.Jobs.Count < 3 || field.Passes.All(p => p.Vehicle == T1)));
        AdvanceUntil(farm, () => field.Passes.Select(p => p.Vehicle).Contains(T3));
        Assert.Equal(2, field.Jobs.Count);
        AdvanceUntil(farm, () => field.Jobs.Count == 0);
        Assert.Equal(PixelCount(farm), Count(farm, GroundCover.YoungCrop));
    }

    [Fact]
    public void Ground_nobody_finishes_holds_the_follower_up_until_somebody_does()
    {
        var farm = Farm(Cultivator(), Drill(), Cultivator());
        Do(farm, new AddJob(T1, Field));
        Do(farm, new AddJob(T2, Field, JobStart.Following));
        var follower = farm.Vehicles[1];
        AdvanceUntil(farm, () => farm.Field(Field)!.Jobs[1].WorkedShareAt(farm.NowMs) > 0.2);
        Do(farm, new RemoveStep(T1, farm.Vehicles[0].Steps[0].Id));

        // The forecast never sees it end, so the player is warned.
        Assert.Contains(Forecast.Run(farm.Copy()).Of(T2), e => e is { Kind: ForecastKind.Wait, Reason: WaitReason.OtherWorkFirst, EndMs: null });
        AdvanceUntil(farm, () => follower.Activity is Standing);
        farm.AdvanceTo(farm.NowMs + 5 * HourMs);
        Assert.NotNull(Assert.IsType<Standing>(follower.Activity).Pass);

        Do(farm, new JoinJob(T3, Field, new JobId(1)));
        AdvanceUntil(farm, () => farm.Field(Field)!.Jobs.Count == 0, () => AssertClaimsAreSound(farm.Field(Field)!));
        Assert.Equal(PixelCount(farm), Count(farm, GroundCover.Drilled));
    }

    [Fact]
    public void Without_the_job_before_a_follower_goes_on_as_far_as_it_can_work()
    {
        foreach (var (tool, canGoOn) in new[] { (Drill(), false), (Cultivator(), true) })
        {
            var farm = Farm(Cultivator(), tool);
            Do(farm, new AddJob(T1, Field));
            Do(farm, new AddJob(T2, Field, JobStart.Following));
            var field = farm.Field(Field)!;
            AdvanceUntil(farm, () => field.Jobs[1].WorkedShareAt(farm.NowMs) > 0.2);
            Do(farm, new RemoveJob(Field, new JobId(1)));
            if (canGoOn)
            {
                AdvanceUntil(farm, () => field.Jobs.Count == 0);
                Assert.Equal(PixelCount(farm), Count(farm, GroundCover.Cultivated));
                continue;
            }
            // The stubble that is left is no ground for a drill, so it waits off the field.
            AdvanceUntil(farm, () => farm.Vehicles[1].Activity is Standing);
            Assert.Equal(WaitReason.GroundNotReady, ((Standing)farm.Vehicles[1].Activity).Reason);
            Assert.Equal(20, farm.Vehicles[1].PoseAt(farm.NowMs).YPx);
            Assert.Empty(field.Passes);
            Assert.InRange(field.Jobs[0].WorkedShareAt(farm.NowMs), 0.2, 0.9);
        }
    }

    [Fact]
    public void A_warning_is_about_the_ground_the_vehicle_really_gets()
    {
        var farm = Farm(Cultivator(), Cultivator());
        Do(farm, new AddJob(T1, Field));
        Do(farm, new AddJob(T2, Field, JobStart.Following));
        Assert.Equal(WorkWarning.ChangesNothing, Forecast.Run(farm.Copy()).Of(T2).Single(e => e.Kind == ForecastKind.Work).Warning);
        AdvanceUntil(farm, () => farm.Vehicles[1].Activity is Working);
        // What is left once the first job is gone is stubble, so there is something to do after all.
        Do(farm, new RemoveJob(Field, new JobId(1)));
        Assert.Null(Forecast.Run(farm.Copy()).Of(T2).Single(e => e.Kind == ForecastKind.Work).Warning);
    }

    [Fact]
    public void Whoever_waits_goes_on_to_its_next_step_when_others_claim_the_last_ground()
    {
        // The wide drill can't claim before the narrow one, which takes strip after strip.
        var farm = Farm(Cultivator(3, 6), Drill(3, 12), Drill(12, 12));
        Do(farm, new AddJob(T1, Field));
        Do(farm, new AddJob(T2, Field, JobStart.Following));
        Do(farm, new JoinJob(T3, Field, new JobId(2)));
        Do(farm, new AddDriveToFarmyard(T3));
        AdvanceUntil(farm, () => farm.Field(Field)!.Jobs.Count == 0, () => AssertClaimsAreSound(farm.Field(Field)!));
        AdvanceUntil(farm, () => farm.Vehicles.All(v => v.Steps.Count == 0));
        Assert.Equal(PixelCount(farm), Count(farm, GroundCover.Drilled));
    }

    [Fact]
    public void A_job_added_between_two_others_is_followed_by_the_later_one()
    {
        // The marker works only what the drill has drilled, and the drill only what the cultivator has cultivated.
        var farm = Farm(Cultivator(), Marker(), Drill());
        Do(farm, new AddJob(T1, Field));
        Do(farm, new AddJob(T2, Field, JobStart.Following));
        Do(farm, new AddJob(T3, Field, JobStart.Following, new JobId(1)));
        Assert.Equal([1, 3, 2], farm.Field(Field)!.Jobs.Select(j => j.Id.Value));
        AdvanceUntil(farm, () => farm.Field(Field)!.Jobs.Count == 0, () => AssertClaimsAreSound(farm.Field(Field)!));
        Assert.Equal(PixelCount(farm), Count(farm, GroundCover.YoungCrop));
    }

    [Fact]
    public void A_job_added_between_two_others_can_wait_for_the_earlier_one()
    {
        var farm = Farm(Cultivator(), Marker(), Drill());
        Do(farm, new AddJob(T1, Field));
        Do(farm, new AddJob(T2, Field, JobStart.Following));
        Do(farm, new AddJob(T3, Field, Behind: new JobId(1)));
        var (field, cultivating) = (farm.Field(Field)!, new JobId(1));
        AdvanceUntil(farm, () => field.Job(cultivating) is null, () => Assert.True(field.Job(cultivating) is null || field.Passes.All(p => p.Job.Id == cultivating)));
        AdvanceUntil(farm, () => field.Jobs.Count == 0);
        Assert.Equal(PixelCount(farm), Count(farm, GroundCover.YoungCrop));
    }

    [Fact]
    public void No_job_can_be_added_in_front_of_one_that_has_started_or_behind_one_that_is_gone()
    {
        var farm = Farm(Cultivator(), Drill(), Cultivator());
        Do(farm, new AddJob(T1, Field));
        Do(farm, new AddJob(T2, Field, JobStart.Following));
        AdvanceUntil(farm, () => farm.Field(Field)!.Jobs.All(j => j.IsStarted));
        var before = farm.StateHash();
        Assert.Equal("A job that has started comes first.", farm.Apply(new AddJob(T3, Field, JobStart.Following, new JobId(1))));
        Assert.Equal("The job is already done.", farm.Apply(new AddJob(T3, Field, JobStart.Following, new JobId(7))));
        Assert.Equal(before, farm.StateHash());
        Do(farm, new AddJob(T3, Field, JobStart.Following, new JobId(2)));
        Assert.Equal([1, 2, 3], farm.Field(Field)!.Jobs.Select(j => j.Id.Value));
    }

    [Fact]
    public void Vehicles_can_join_and_leave_and_jobs_can_come_and_go_at_any_time()
    {
        var added = 0;
        for (var seed = 0; seed < 12; seed++)
        {
            var random = new Random(seed);
            var farm = Farm(Cultivator(), Cultivator(3, 12), Cultivator(7.5, 8), Cultivator(4, 11));
            var field = farm.Field(Field)!;
            Do(farm, new AddJob(T1, Field));
            Do(farm, new AddJob(T2, Field, JobStart.Following));
            Do(farm, new AddJob(T3, Field, JobStart.Following));
            for (var change = 0; change < 30 && field.Jobs.Count > 0; change++)
            {
                farm.AdvanceTo(farm.NowMs + random.NextInt64(1, 5 * MinuteMs));
                AssertClaimsAreSound(field);
                if (field.Jobs.Count == 0) break;
                var vehicle = farm.Vehicles[random.Next(4)];
                var job = field.Jobs[random.Next(field.Jobs.Count)];
                if (random.Next(15) == 0) Do(farm, new RemoveJob(Field, job.Id));
                // Refused if the job behind has started. Then the vehicle joins one instead.
                else if (vehicle.Steps.Count == 0 && random.Next(3) == 0 && farm.Apply(new AddJob(vehicle.Id, Field, (JobStart)random.Next(2), job.Id)) is null) added++;
                else if (vehicle.Steps.Count == 0) Do(farm, new JoinJob(vehicle.Id, Field, job.Id));
                else if (random.Next(2) == 0) Do(farm, new RemoveStep(vehicle.Id, vehicle.Steps[0].Id));
                // Moving a job is refused if it has started; what matters is that it breaks nothing.
                else farm.Apply(new MoveJob(Field, job.Id, random.Next(field.Jobs.Count)));
                AssertClaimsAreSound(field);
            }
            TakeOver(T1);
            AdvanceUntil(farm, () =>
            {
                // Somebody may be gone who had ground when the last change was made.
                TakeOver(T4);
                return field.Jobs.Count == 0;
            }, () => AssertClaimsAreSound(field));

            // A vehicle that had a later job in front of an earlier one would wait for itself, so it takes them all in order.
            void TakeOver(VehicleId vehicle)
            {
                if (!farm.AbandonedJobs().Any()) return;
                if (farm.Vehicles.Single(v => v.Id == vehicle).Steps.Count > 0) Do(farm, new ClearQueue(vehicle));
                foreach (var job in farm.AbandonedJobs().ToList()) Do(farm, new JoinJob(vehicle, Field, job.Id));
            }
            Assert.All(farm.Vehicles, v => Assert.Null(v.Activity.Pass));
        }
        Assert.True(added > 5);
    }

    /// <summary>Three jobs in a row with shared ones, some of the vehicles slowed down or waiting, one of them leaving and coming back.</summary>
    private static readonly (long AtMs, Command Command)[] Game =
    [
        (0, new AddJob(T1, Field)),
        (0, new AddJob(T4, Field, JobStart.Following)),
        (0, new AddJob(T2, Field, JobStart.Following, new JobId(1))),
        (0, new JoinJob(T3, Field, new JobId(3))),
        (0, new AddDriveToFarmyard(T3)),
        (1_234_567, new RemoveStep(T2, new StepId(3))),
        (1_500_001, new JoinJob(T2, Field, new JobId(3))),
        (2_200_003, new RemoveStep(T1, new StepId(1))),
        (2_500_000, new JoinJob(T1, Field, new JobId(1))),
    ];

    private static FarmSimulation Play(long endMs, Func<long> step, IEnumerable<(long, Command)> commands)
    {
        var farm = Farm(Cultivator(6, 7), Drill(6, 12), Drill(4, 12), Marker(9, 10));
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
        foreach (var end in new[] { 1_300_000, 2_300_000, 12 * HourMs })
        {
            var once = Play(end, () => end, Game);
            var random = new Random(5);
            foreach (var step in new Func<long>[] { () => 1000, () => 60_000, () => 1_440_000, () => random.NextInt64(1, HourMs) })
                Assert.Equal(once.StateHash(), Play(end, step, Game).StateHash());
            Assert.Equal(once.StateHash(), Play(end, () => 60_000, once.Commands.Select(c => (c.AtMs, c.Command))).StateHash());
        }
        Assert.Empty(Play(12 * HourMs, () => HourMs, Game).Field(Field)!.Jobs);
    }

    [Fact]
    public void A_copy_and_a_reloaded_save_go_on_the_same_way_whatever_the_vehicles_are_doing()
    {
        var sawWaitOnField = false;
        for (var atMs = 200_000L; atMs < 4_000_000; atMs += 260_000)
        {
            var farm = Play(atMs, () => atMs, Game);
            sawWaitOnField |= farm.Vehicles.Any(v => v.Activity is Standing { Pass: not null });
            var before = farm.StateHash();
            var copy = farm.Copy();
            var reloaded = SaveTestFarms.Reloaded(Map(), farm);
            Assert.Equal(before, copy.StateHash());
            copy.AdvanceTo(10 * HourMs);
            reloaded.AdvanceTo(10 * HourMs);
            Assert.Equal(before, farm.StateHash());
            farm.AdvanceTo(10 * HourMs);
            Assert.Equal(farm.StateHash(), copy.StateHash());
            Assert.Equal(farm.StateHash(), reloaded.StateHash());
        }
        Assert.True(sawWaitOnField);
    }

    [Fact]
    public void What_happens_is_what_was_forecast()
    {
        var farm = Play(2_600_000, () => 60_000, Game);
        var forecast = Forecast.Run(farm.Copy());
        foreach (var (vehicle, entry) in farm.Vehicles.SelectMany(v => forecast.Of(v.Id).Select(e => (v, e))).OrderBy(p => p.e.EndMs))
        {
            Assert.NotNull(entry.EndMs);
            if (entry.EndMs - 1 < farm.NowMs) continue;
            farm.AdvanceTo(entry.EndMs.Value - 1);
            Assert.Equal(entry.Step, vehicle.Activity.Step);
            Assert.Equal(entry.Kind, vehicle.Activity switch { Driving => ForecastKind.Drive, ChangingImplement => ForecastKind.ChangeImplement, Working or { Pass: not null } => ForecastKind.Work, _ => ForecastKind.Wait });
        }
        farm.AdvanceTo(farm.NowMs + 1);
        Assert.All(farm.Vehicles, v => Assert.Empty(v.Steps));
    }

    [Fact]
    public void Stops_between_strips_are_part_of_the_work_in_the_forecast()
    {
        var farm = Farm(Cultivator(3, 5), Drill(6, 12));
        Do(farm, new AddJob(T1, Field));
        Do(farm, new AddJob(T2, Field, JobStart.Following));
        Assert.Equal([ForecastKind.Drive, ForecastKind.Wait, ForecastKind.Drive, ForecastKind.Work, ForecastKind.Drive], Forecast.Run(farm.Copy()).Of(T2).Select(e => e.Kind));
        var follower = farm.Vehicles[1];
        AdvanceUntil(farm, () => follower.Activity is Working);
        var startMs = follower.Activity.StartMs;

        // A forecast made during a stop or after it still shows the work from its start.
        AdvanceUntil(farm, () => follower.Activity is Standing { Pass: not null });
        AssertWorksSinceStart();
        AdvanceUntil(farm, () => follower.Activity is Working);
        AssertWorksSinceStart();

        void AssertWorksSinceStart()
        {
            var entry = Forecast.Run(farm.Copy()).Of(T2)[0];
            Assert.Equal((ForecastKind.Work, follower.Steps[0], startMs), (entry.Kind, entry.Step, entry.StartMs));
        }
    }
}
