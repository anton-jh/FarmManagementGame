using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using FarmGame.Tests.Saves;
using static FarmGame.Tests.Simulation.FarmSimulationTests;
using static FarmGame.Tests.Simulation.GrainTests;
using static FarmGame.Tests.Simulation.TrailerTests;

namespace FarmGame.Tests.Simulation;

/// <summary>Tractors that take the grain from combines while they work (07, Support jobs).</summary>
public sealed class SupportTests
{
    private static readonly JobId Harvest = new(1);

    private static void QueueSupport(FarmSimulation farm, VehicleId tractor, ImplementId trailer)
    {
        Do(farm, new AddAttachImplement(tractor, trailer, Hitch));
        Do(farm, new AddSupportJob(tractor, Ripe, Harvest));
    }

    private static FarmSimulation Supported(int combines, int tractors)
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        if (combines > 1) Do(farm, new JoinJob(Combine2, Ripe, Harvest));
        QueueSupport(farm, Tractor, Trailer1);
        if (tractors > 1) QueueSupport(farm, Tractor2, Trailer2);
        return farm;
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(2, 2)]
    public void All_grain_gets_to_the_farmyard_without_any_other_order(int combines, int tractors)
    {
        var farm = Supported(combines, tractors);
        AdvanceUntil(farm, () =>
        {
            AssertNothingIsLost(farm);
            return farm.Vehicles.All(v => v.Steps.Count == 0);
        });
        Assert.Equal(farm.Field(Ripe)!.Pixels.Pixels.PixelCount * GramsPerPixel, farm.BinSite.Grain.Grams);
        Assert.Empty(farm.Alerts);
    }

    [Fact]
    public void A_tractor_can_support_from_a_spot_on_the_field()
    {
        var farm = TwoCombinesUnderWay();
        var spot = CutSpot(farm);
        Do(farm, new AddAttachImplement(Tractor, Trailer1, Hitch));
        Do(farm, new AddDriveToSpot(Tractor, Ripe, spot.X, spot.Y));
        Do(farm, new AddSupportJob(Tractor, Ripe, Harvest));
        AdvanceUntil(farm, () => farm.Vehicles.Take(2).Any(v => v.Activity is Emptying));
        AdvanceUntil(farm, () =>
        {
            AssertNothingIsLost(farm);
            return farm.Vehicles.All(v => v.Steps.Count == 0);
        });
        Assert.Equal(farm.Field(Ripe)!.Pixels.Pixels.PixelCount * GramsPerPixel, farm.BinSite.Grain.Grams);
        Assert.Empty(farm.Alerts);
    }

    [Fact]
    public void A_free_tractor_is_there_about_when_the_tank_is_full()
    {
        var farm = Supported(1, 1);
        var (combine, tractor) = (farm.Vehicles[0], farm.Vehicles[2]);
        AdvanceUntil(farm, () => tractor.Activity is Standing { Reason: WaitReason.NothingToCollect });
        Assert.Null(tractor.StandsAt);
        long waitedMs = 0;
        var emptied = 0;
        farm.ActivityBegan = v =>
        {
            if (v == combine && v.Activity is Emptying) emptied++;
        };
        while (emptied < 2)
        {
            farm.AdvanceTo(farm.NowMs + 1000);
            if (combine.Activity is Standing) waitedMs += 1000;
        }
        // It hears of it when the combine claims the strip, which can be too late by seconds. It stands along the combine.
        Assert.InRange(waitedMs, 0, 5000);
        var (one, other) = (combine.PoseAt(farm.NowMs), tractor.PoseAt(farm.NowMs));
        Assert.Equal((one.DirectionX, one.DirectionY), (other.DirectionX, other.DirectionY));
    }

    [Fact]
    public void The_combine_that_is_full_first_is_served_first()
    {
        var farm = TwoCombinesUnderWay();
        AdvanceUntil(farm, () => farm.Vehicles.Take(2).All(v => v.Activity is Standing { Reason: WaitReason.TankFull }));
        var first = farm.Vehicles.Take(2).MinBy(v => v.Activity.StartMs)!;
        QueueSupport(farm, Tractor, Trailer1);
        AdvanceUntil(farm, () => farm.Vehicles.Take(2).Any(v => v.Activity is Emptying));
        Assert.IsType<Emptying>(first.Activity);
    }

    [Fact]
    public void A_combine_that_is_full_where_its_first_strip_starts_is_emptied_there()
    {
        // Fields 3 and 4 are ripe.
        var farm = new FarmSimulation(Map(), LargerConfig with { StartCovers = ValueList.Of(GroundCover.RipeCrop, GroundCover.Stubble, GroundCover.Stubble, GroundCover.RipeCrop) });
        Do(farm, new AddJob(Combine, Ripe));
        var combine = farm.Vehicles[0];
        AdvanceUntil(farm, () => combine.Activity is Standing { Reason: WaitReason.TankFull });
        Do(farm, new AddJob(Combine, new FieldId(3)) { At = QueuePlace.Instead });
        Do(farm, new AddAttachImplement(Tractor, Trailer1, Hitch));
        Do(farm, new AddSupportJob(Tractor, new FieldId(3), new JobId(2)));
        AdvanceUntil(farm, () => combine.Activity is Standing { Reason: WaitReason.TrailerComing });
        var arrivals = 0;
        farm.ActivityBegan = v => arrivals += v.Activity is Standing { Reason: WaitReason.Collecting } ? 1 : 0;
        AdvanceUntil(farm, () => combine.Activity is Emptying);
        Assert.Equal(1, arrivals);
        // The tractor stood where the strip starts, so it has to make way.
        AdvanceUntil(farm, () => combine.Activity is Working);
        Assert.DoesNotContain(farm.Alerts, a => a.Kind == AlertKind.Blocked);
    }

    [Fact]
    public void Two_tractors_go_to_different_combines()
    {
        var farm = TwoCombinesUnderWay();
        AdvanceUntil(farm, () => farm.Vehicles.Take(2).All(v => v.Activity is Standing { Reason: WaitReason.TankFull }));
        QueueSupport(farm, Tractor, Trailer1);
        QueueSupport(farm, Tractor2, Trailer2);
        AdvanceUntil(farm, () => farm.Vehicles.Take(2).All(v => v.Activity is Emptying));
    }

    [Fact]
    public void A_combine_that_loses_its_support_tells_the_player()
    {
        var farm = Supported(1, 1);
        var (combine, tractor) = (farm.Vehicles[0], farm.Vehicles[2]);
        AdvanceUntil(farm, () => combine.Activity is Emptying);
        Do(farm, new RemoveStep(Tractor, tractor.Steps[0].Id));
        AssertNothingIsLost(farm);
        AdvanceUntil(farm, () => farm.Alerts.Any(a => a.Kind == AlertKind.TankFull));
        Assert.IsType<Standing>(combine.Activity);
        AssertNothingIsLost(farm);
    }

    [Fact]
    public void Support_ends_when_the_job_is_taken_away()
    {
        var farm = Supported(1, 1);
        AdvanceUntil(farm, () => farm.Vehicles[0].Activity is Emptying);
        farm.AdvanceTo(farm.NowMs + 20_000);
        Do(farm, new RemoveStep(Combine, farm.Vehicles[0].Steps[0].Id));
        AdvanceUntil(farm, () => farm.Vehicles[2].Steps.Count == 0);
        Assert.True(farm.BinSite.Grain.Grams > 0);
        AssertNothingIsLost(farm);
    }

    [Fact]
    public void Commands_that_make_no_sense_are_refused()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Assert.Equal("The job is already done.", farm.Apply(new AddSupportJob(Tractor, Ripe, Harvest)));
        Do(farm, new AddJob(Combine, Ripe));
        Assert.Equal("Tractor 1 won't have a trailer then.", farm.Apply(new AddSupportJob(Tractor, Ripe, Harvest)));
    }

    [Fact]
    public void A_tractor_can_only_support_where_its_queue_gives_it_a_trailer()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        Do(farm, new AddAttachImplement(Tractor, Trailer1, Hitch));
        var support = new AddSupportJob(Tractor, Ripe, Harvest);
        Assert.Null(farm.ProblemWith(support with { At = QueuePlace.End }));
        Assert.Null(farm.ProblemWith(support with { At = new QueuePlace.First(farm.LastStep) }));
        Assert.Equal("Tractor 1 won't have a trailer then.", farm.ProblemWith(support with { At = QueuePlace.Instead }));
        Assert.Equal("Tractor 1 won't have a trailer then.", farm.ProblemWith(support with { At = QueuePlace.Front }));
    }

    private static FarmSimulation Play(long endMs, Func<long> step)
    {
        var farm = Supported(2, 2);
        while (farm.NowMs < endMs) farm.AdvanceTo(Math.Min(endMs, farm.NowMs + step()));
        return farm;
    }

    [Fact]
    public void Speed_doesnt_change_the_result()
    {
        foreach (var end in new[] { HourMs / 2 + 123_456, HourMs + 5, 2 * HourMs, 12 * HourMs })
        {
            var once = Play(end, () => end).StateHash();
            var random = new Random(5);
            foreach (var step in new Func<long>[] { () => 1000, () => 60_000, () => 1_440_000, () => random.NextInt64(1, HourMs) })
                Assert.Equal(once, Play(end, step).StateHash());
        }
    }

    [Fact]
    public void A_copy_and_a_reloaded_save_go_on_the_same_way_at_any_time()
    {
        var seen = new HashSet<string>();
        for (var atMs = 1L; atMs < 3 * HourMs; atMs += 101_515)
        {
            var farm = Play(atMs, () => atMs);
            foreach (var vehicle in farm.Vehicles) seen.Add($"{vehicle.Activity.GetType().Name} {(vehicle.Activity as Standing)?.Reason}");
            var copy = farm.Copy();
            var reloaded = SaveTestFarms.Reloaded(Map(), farm);
            Assert.Equal(farm.StateHash(), copy.StateHash());
            copy.AdvanceTo(8 * HourMs);
            reloaded.AdvanceTo(8 * HourMs);
            farm.AdvanceTo(8 * HourMs);
            Assert.Equal(farm.StateHash(), copy.StateHash());
            Assert.Equal(farm.StateHash(), reloaded.StateHash());
        }
        // The times would be useless if they missed what they are for.
        Assert.Contains("Emptying ", seen);
        Assert.Contains("Standing Collecting", seen);
        Assert.Contains("Standing NothingToCollect", seen);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void The_forecast_shows_a_harvest_as_one_entry_with_its_pauses(int combines)
    {
        var farm = Supported(combines, 1);
        var forecast = Forecast.Run(farm.Copy());
        var changes = new List<(Vehicle Vehicle, long AtMs, bool IsWorking)>();
        farm.ActivityBegan = v => changes.Add((v, farm.NowMs, v.Activity is Working));
        AdvanceUntil(farm, () => farm.Vehicles.All(v => v.Steps.Count == 0));
        foreach (var combine in farm.Vehicles.Take(combines))
        {
            var work = Assert.Single(forecast.Of(combine.Id), e => e.Kind == ForecastKind.Work);
            Assert.DoesNotContain(forecast.Of(combine.Id), e => e.Step == work.Step && e.Kind is ForecastKind.Wait or ForecastKind.Empty);
            Assert.True(work.Pauses.Count(p => p.Kind == ForecastKind.Empty) > 1);

            // Between the pauses, and only there, it works.
            bool IsWorkingAt(long ms) => changes.Last(c => c.Vehicle == combine && c.AtMs <= ms).IsWorking;
            Assert.True(IsWorkingAt(work.StartMs));
            foreach (var (_, atMs, isWorking) in changes.Where(c => c.Vehicle == combine && c.AtMs >= work.StartMs && c.AtMs < work.EndMs))
                Assert.Equal(IsWorkingAt(atMs), !work.Pauses.Any(p => p.StartMs <= atMs && atMs < p.EndMs));
        }
        if (combines > 1) Assert.Contains(farm.Vehicles.Take(combines).SelectMany(v => forecast.WithPauses(v.Id)), e => e is { Kind: ForecastKind.Wait, Reason: WaitReason.TrailerComing, EndMs: not null });
    }

    [Fact]
    public void A_harvest_keeps_its_start_in_the_forecast_through_its_pauses()
    {
        var farm = Supported(2, 1);
        var combine = farm.Vehicles[0];
        AdvanceUntil(farm, () => combine.Activity is Working);
        var startMs = combine.Activity.StartMs;
        AdvanceUntil(farm, () => combine.Activity is Standing { Reason: WaitReason.TrailerComing });
        AssertStarted();
        AdvanceUntil(farm, () => combine.Activity is Emptying);
        AssertStarted();
        AdvanceUntil(farm, () => combine.Activity is Working);
        AssertStarted();

        void AssertStarted()
        {
            foreach (var same in new[] { farm, SaveTestFarms.Reloaded(Map(), farm) })
            {
                var entry = Forecast.Run(same.Copy()).Of(Combine)[0];
                Assert.Equal((ForecastKind.Work, startMs), (entry.Kind, entry.StartMs));
                Assert.True(entry.EndMs > farm.NowMs);
            }
        }
    }

    [Fact]
    public void A_harvest_that_never_goes_on_ends_with_a_wait_of_its_own()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        var entries = Forecast.Run(farm.Copy()).Of(Combine);
        Assert.Equal([ForecastKind.Drive, ForecastKind.Work, ForecastKind.Wait], entries.Select(e => e.Kind));
        Assert.Empty(entries[1].Pauses);
        Assert.Equal((WaitReason.TankFull, null, entries[1].EndMs!.Value), (entries[2].Reason!.Value, entries[2].EndMs, entries[2].StartMs));

        // Also when it stands there already.
        AdvanceUntil(farm, () => farm.Vehicles[0].Activity is Standing);
        Assert.Equal([(ForecastKind.Work, entries[1].StartMs), (ForecastKind.Wait, entries[2].StartMs)], Forecast.Run(farm.Copy()).Of(Combine).Select(e => (e.Kind, e.StartMs)));
    }

    [Fact]
    public void The_forecast_shows_support_as_one_entry_from_its_start()
    {
        var farm = Play(1, () => 1);
        var early = Assert.Single(Forecast.Run(farm.Copy()).Of(Tractor), e => e.Kind == ForecastKind.Support);
        Assert.NotNull(early.EndMs);
        farm.AdvanceTo((early.StartMs + early.EndMs.Value) / 2);
        Assert.Equal(early, Assert.Single(Forecast.Run(farm.Copy()).Of(Tractor), e => e.Kind == ForecastKind.Support));
        AdvanceUntil(farm, () => farm.Vehicles.All(v => v.Steps.Count == 0));
        Assert.InRange(farm.NowMs, early.EndMs.Value, long.MaxValue);
    }
}
