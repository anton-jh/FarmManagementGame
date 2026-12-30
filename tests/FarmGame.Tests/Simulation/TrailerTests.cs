using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using FarmGame.Tests.Saves;
using static FarmGame.Tests.Simulation.FarmSimulationTests;
using static FarmGame.Tests.Simulation.GrainTests;

namespace FarmGame.Tests.Simulation;

/// <summary>Trailers on the field and what stands in the way of work (07, Emptying combines and Blocking).</summary>
public sealed class TrailerTests
{
    internal static readonly VehicleId Tractor = Cultivator, Tractor2 = Cultivator2;
    internal static readonly ImplementId Trailer1 = new("trailer-1"), Trailer2 = new("trailer-2");

    /// <summary>A spot on ground that is cut, away from its edges.</summary>
    internal static (double X, double Y) CutSpot(FarmSimulation farm)
    {
        bool IsCut(int x, int y) => farm.Field(Ripe)!.Has(x, y) && farm.Ground.Cells[y * farm.World.WidthPx + x] == GroundCover.Stubble;
        var pixels = farm.Field(Ripe)!.Pixels.Pixels;
        for (var y = pixels.Top; y < pixels.Bottom; y++)
        for (var x = 0; x < farm.World.WidthPx; x++)
            if (IsCut(x, y) && IsCut(x - 2, y) && IsCut(x + 2, y) && IsCut(x, y - 2) && IsCut(x, y + 2)) return (x + 0.5, y + 0.5);
        throw new InvalidOperationException("Nothing is cut.");
    }

    /// <summary>Two combines share the ripe field, and have cut some of it.</summary>
    internal static FarmSimulation TwoCombinesUnderWay()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        Do(farm, new JoinJob(Combine2, Ripe, new JobId(1)));
        farm.AdvanceTo(HourMs / 6);
        Assert.NotEqual(0, CutPixels(farm));
        return farm;
    }

    private static GrainContainer Load(FarmSimulation farm, ImplementId trailer) => farm.Implement(trailer)!.Load!;

    private static void QueueLeave(FarmSimulation farm, VehicleId tractor, ImplementId trailer, (double X, double Y) spot)
    {
        Do(farm, new AddAttachImplement(tractor, trailer, Hitch));
        Do(farm, new AddLeaveImplement(tractor, trailer, Ripe, spot.X, spot.Y));
    }

    private static void QueueHaul(FarmSimulation farm, VehicleId tractor, (double X, double Y) spot, int times)
    {
        for (var i = 0; i < times; i++)
        {
            Do(farm, new AddDriveToSpot(tractor, Ripe, spot.X, spot.Y));
            Do(farm, new AddWaitForTrailer(tractor));
            Do(farm, new AddEmptyAtFarmyard(tractor));
        }
    }

    [Fact]
    public void Combines_empty_into_trailers_left_on_the_field_and_leave_empty()
    {
        var farm = TwoCombinesUnderWay();
        var spot = CutSpot(farm);
        QueueLeave(farm, Tractor, Trailer1, spot);
        QueueLeave(farm, Tractor2, Trailer2, (spot.X, spot.Y + 30));
        AdvanceUntil(farm, () =>
        {
            AssertNothingIsLost(farm);
            return farm.Vehicles.All(v => v.Steps.Count == 0);
        });
        Assert.Equal(farm.Field(Ripe)!.Pixels.Pixels.PixelCount, CutPixels(farm));
        Assert.All(farm.Vehicles.Take(2), v => Assert.Equal(0, v.Tank!.Grams));
        Assert.Equal(CutPixels(farm) * GramsPerPixel, Load(farm, Trailer1).Grams + Load(farm, Trailer2).Grams);
        Assert.Empty(farm.Alerts);
        Assert.Equal(spot, (farm.Implement(Trailer1)!.LeftAt!.Pose.XPx, farm.Implement(Trailer1)!.LeftAt!.Pose.YPx));
    }

    [Fact]
    public void A_tractor_waits_on_the_field_with_its_trailer_and_takes_the_grain_home()
    {
        var farm = TwoCombinesUnderWay();
        var spot = CutSpot(farm);
        Do(farm, new AddAttachImplement(Tractor, Trailer1, Hitch));
        QueueHaul(farm, Tractor, spot, times: 2);
        var tractor = farm.Vehicles[2];
        AdvanceUntil(farm, () => tractor.Activity is Standing { Reason: WaitReason.TrailerNotFull });
        Assert.Equal(spot, (tractor.StandsAt!.Pose.XPx, tractor.StandsAt.Pose.YPx));
        AdvanceUntil(farm, () => tractor.Steps[0] is EmptyAtFarmyard);
        Assert.Equal(18_000_000, Load(farm, Trailer1).Grams);
        AdvanceUntil(farm, () =>
        {
            AssertNothingIsLost(farm);
            return farm.Vehicles.All(v => v.Steps.Count == 0);
        });
        Assert.Equal(farm.Field(Ripe)!.Pixels.Pixels.PixelCount, CutPixels(farm));
        Assert.InRange(farm.BinSite.Grain.Grams, 18_000_001, long.MaxValue);
        // Those that finished while the trailer was away took their grain along, and the player was told.
        Assert.Equal(farm.Vehicles.Take(2).Where(v => v.Tank!.Grams > 0).Select(v => (v.Id, v.Tank!.Grams)),
            farm.Alerts.Where(a => a.Kind == AlertKind.LeftWithGrain).OrderBy(a => a.Vehicle).Select(a => (a.Vehicle, a.GrainGrams)));
    }

    [Fact]
    public void A_trailer_that_leaves_while_it_is_filled_keeps_what_it_got()
    {
        var farm = TwoCombinesUnderWay();
        Do(farm, new AddAttachImplement(Tractor, Trailer1, Hitch));
        QueueHaul(farm, Tractor, CutSpot(farm), times: 1);
        AdvanceUntil(farm, () => farm.Vehicles[0].Activity is Emptying);
        farm.AdvanceTo(farm.Vehicles[0].Activity.StartMs + 20_000);
        var load = Load(farm, Trailer1).Grams;
        Assert.InRange(load, 2_000_000, 18_000_000);
        // The wait is taken out, so the tractor drives off.
        Do(farm, new RemoveStep(Tractor, farm.Vehicles[2].Steps[0].Id));
        Assert.IsNotType<Emptying>(farm.Vehicles[0].Activity);
        Assert.Equal(load, Load(farm, Trailer1).Grams);
        AssertNothingIsLost(farm);
        AdvanceUntil(farm, () => farm.Vehicles[2].Steps.Count == 0);
        Assert.Equal(load, farm.BinSite.Grain.Grams);
        AssertNothingIsLost(farm);
    }

    [Fact]
    public void A_full_combine_goes_on_by_itself_when_a_trailer_comes()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        AdvanceUntil(farm, () => farm.Vehicles[0].Activity is Standing);
        var cut = CutPixels(farm);
        QueueLeave(farm, Tractor, Trailer1, CutSpot(farm));
        AdvanceUntil(farm, () => CutPixels(farm) > cut);
        Assert.IsType<Working>(farm.Vehicles[0].Activity);
        Assert.InRange(Load(farm, Trailer1).Grams, 9_000_000 - 10 * 2 * GramsPerPixel, 9_000_000);
        AssertNothingIsLost(farm);
    }

    [Fact]
    public void Work_stops_for_what_stands_in_the_way_and_goes_on_when_it_has_left()
    {
        var farm = new FarmSimulation(Map(), Config);
        const double x = 565, y = 120;
        Do(farm, new AddDriveToSpot(Tractor, Ripe, x, y));
        Do(farm, new AddWaitUntil(Tractor, 5 * HourMs));
        Do(farm, new AddDriveToFarmyard(Tractor));
        AdvanceUntil(farm, () => farm.Vehicles[2].Activity is Standing);
        Do(farm, new AddJob(Combine, Ripe));
        var combine = farm.Vehicles[0];
        AdvanceUntil(farm, () => combine.Activity is Standing { Reason: WaitReason.Blocked });
        var pose = combine.PoseAt(farm.NowMs);
        Assert.InRange(Math.Abs(pose.YPx - y), 0, 1.5);
        var blockedMs = combine.Activity.StartMs;
        farm.AdvanceTo(blockedMs + HourMs);
        Assert.Equal((blockedMs, AlertKind.Blocked, Combine), Assert.Single(farm.Alerts) is var a ? (a.AtMs, a.Kind, a.Vehicle) : default);
        Assert.Equal(pose, combine.PoseAt(farm.NowMs));

        farm.AdvanceTo(5 * HourMs);
        Assert.IsType<Working>(combine.Activity);
        AdvanceUntil(farm, () => combine.Steps.Count == 0);
        Assert.Equal(farm.Field(Ripe)!.Pixels.Pixels.PixelCount, CutPixels(farm));
        AssertNothingIsLost(farm);
    }

    [Theory]
    [InlineData(4 * 60_000, 0)]
    [InlineData(6 * 60_000, 1)]
    public void The_player_only_hears_of_long_blocks(long blockedForMs, int alerts)
    {
        FarmSimulation Farm(long untilMs)
        {
            var farm = new FarmSimulation(Map(), Config);
            Do(farm, new AddDriveToSpot(Tractor, Ripe, 565, 120));
            Do(farm, new AddWaitUntil(Tractor, untilMs));
            Do(farm, new AddDriveToFarmyard(Tractor));
            farm.AdvanceTo(HourMs / 6);
            Do(farm, new AddJob(Combine, Ripe));
            return farm;
        }

        var first = Farm(50 * HourMs);
        AdvanceUntil(first, () => first.Vehicles[0].Activity is Standing { Reason: WaitReason.Blocked });
        var farm = Farm(first.Vehicles[0].Activity.StartMs + blockedForMs);
        AdvanceUntil(farm, () => farm.Vehicles.All(v => v.Steps.Count == 0));
        Assert.Equal(alerts, farm.Alerts.Count(a => a.Kind == AlertKind.Blocked));
    }

    [Fact]
    public void A_trailer_left_with_grain_can_be_fetched_on_the_field()
    {
        var farm = TwoCombinesUnderWay();
        QueueLeave(farm, Tractor, Trailer1, CutSpot(farm));
        AdvanceUntil(farm, () => Load(farm, Trailer1).Grams > 0);
        Do(farm, new AddAttachImplement(Tractor2, Trailer1, Hitch));
        Do(farm, new AddEmptyAtFarmyard(Tractor2));
        AdvanceUntil(farm, () => farm.Vehicles[3].Steps.Count == 0);
        Assert.Null(farm.Implement(Trailer1)!.LeftAt);
        Assert.True(farm.Vehicles[3].Mounted.Has(Trailer1));
        Assert.True(farm.BinSite.Grain.Grams > 0);
        Assert.Equal(0, Load(farm, Trailer1).Grams);
        AssertNothingIsLost(farm);
    }

    [Fact]
    public void On_a_field_an_implement_in_the_way_isnt_taken_off()
    {
        var farm = TwoCombinesUnderWay();
        QueueLeave(farm, Tractor, Trailer1, CutSpot(farm));
        AdvanceUntil(farm, () => farm.Vehicles[2].Steps.Count == 0);
        Do(farm, new AddAttachImplement(Tractor2, Trailer2, Hitch));
        Do(farm, new AddAttachImplement(Tractor2, Trailer1, Hitch));
        AdvanceUntil(farm, () => farm.Vehicles[3].Activity is Standing { Reason: WaitReason.MountingPointTaken });
        Assert.True(farm.Vehicles[3].Mounted.Has(Trailer2));
        farm.AdvanceTo(farm.NowMs + HourMs);
        Assert.IsType<Standing>(farm.Vehicles[3].Activity);
    }

    [Fact]
    public void Commands_that_make_no_sense_are_refused()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Assert.Equal("The spot isn't on the field.", farm.Apply(new AddDriveToSpot(Tractor, Ripe, 1, 1)));
        Assert.Equal("The spot isn't on the field.", farm.Apply(new AddDriveToSpot(Tractor, Ripe, double.NaN, 100)));
        Assert.Equal("Tractor 1 won't have Trailer 1 then.", farm.Apply(new AddLeaveImplement(Tractor, Trailer1, Ripe, 550, 100)));
        Assert.Equal("There is no implement 'plough'.", farm.Apply(new AddLeaveImplement(Tractor, new ImplementId("plough"), Ripe, 550, 100)));
        Assert.Equal("Tractor 1 won't have a trailer then.", farm.Apply(new AddWaitForTrailer(Tractor)));
        Do(farm, new AddAttachImplement(Tractor, Trailer1, Hitch));
        Assert.Equal("Tractor 1 has to drive to a spot on a field first.", farm.Apply(new AddWaitForTrailer(Tractor)));
        Do(farm, new AddDriveToSpot(Tractor, Ripe, 550, 100));
        Do(farm, new AddWaitForTrailer(Tractor));
        Do(farm, new AddWaitForTrailer(Tractor));
    }

    [Fact]
    public void A_tractor_can_only_wait_for_its_trailer_where_its_queue_has_it_on_a_field()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddAttachImplement(Tractor, Trailer1, Hitch));
        AdvanceUntil(farm, () => farm.Vehicles[2].Steps.Count == 0);
        Do(farm, new AddDriveToSpot(Tractor, Ripe, 550, 100));
        var wait = new AddWaitForTrailer(Tractor);
        const string notOnField = "Tractor 1 has to drive to a spot on a field first.";
        Assert.Null(farm.ProblemWith(wait with { At = QueuePlace.End }));
        Assert.Equal(notOnField, farm.ProblemWith(wait with { At = QueuePlace.Instead }));
        Assert.Equal(notOnField, farm.ProblemWith(wait with { At = QueuePlace.Front }));

        Do(farm, new AddDriveToFarmyard(Tractor));
        Assert.Equal(notOnField, farm.ProblemWith(wait with { At = QueuePlace.End }));
    }

    [Theory]
    [InlineData(1_000, new long[] { 400, 300 }, 700)]
    [InlineData(500, new long[] { 400, 300 }, 500)]
    [InlineData(500, new long[] { 100, 900, 901 }, 500)]
    [InlineData(7, new long[] { 900, 901, 902 }, 7)]
    [InlineData(1, new long[] { 900, 901 }, 1)]
    public void Several_fill_a_container_together_but_never_more_than_fits(long room, long[] loads, long expected)
    {
        var to = new GrainContainer(room);
        var from = loads.Select(grams =>
        {
            var tank = new GrainContainer(grams);
            tank.Add(grams);
            return tank;
        }).ToList();
        var transfers = from.Select(tank => new GrainTransfer(tank, to, 100, 0)).ToList();
        GrainTransfer.PlanInto(to, transfers, 0);
        for (var ms = 0; ms <= transfers.Max(t => t.EndMs); ms += 100)
        {
            foreach (var transfer in transfers) transfer.BringUpToDate(ms);
            Assert.Equal(loads.Sum(), to.Grams + from.Sum(t => t.Grams));
        }
        foreach (var transfer in transfers) transfer.BringUpToDate(transfer.EndMs);
        Assert.Equal(expected, to.Grams);
    }

    /// <summary>Everything at once: a trailer left behind and fetched, one hauled twice, two combines, and one that stands in the way for a while.</summary>
    private static FarmSimulation Play(long endMs, Func<long> step)
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        void To(long ms)
        {
            while (farm.NowMs < Math.Min(ms, endMs)) farm.AdvanceTo(Math.Min(Math.Min(ms, endMs), farm.NowMs + step()));
        }

        Do(farm, new AddJob(Combine, Ripe));
        Do(farm, new JoinJob(Combine2, Ripe, new JobId(1)));
        To(HourMs / 6);
        var spot = CutSpot(farm);
        QueueLeave(farm, Tractor, Trailer1, spot);
        Do(farm, new AddWaitForJob(Tractor, Ripe, new JobId(1)));
        Do(farm, new AddAttachImplement(Tractor, Trailer1, Hitch));
        Do(farm, new AddEmptyAtFarmyard(Tractor));
        Do(farm, new AddAttachImplement(Tractor2, Trailer2, Hitch));
        QueueHaul(farm, Tractor2, (spot.X, spot.Y + 40), times: 2);
        Do(farm, new AddDriveToSpot(Drill, Ripe, 565, 120));
        Do(farm, new AddWaitUntil(Drill, 2 * HourMs));
        Do(farm, new AddDriveToFarmyard(Drill));
        To(endMs);
        return farm;
    }

    [Fact]
    public void Speed_doesnt_change_the_result()
    {
        foreach (var end in new[] { HourMs + 123_456, 3 * HourMs / 2, 2 * HourMs, 3 * HourMs, 12 * HourMs })
        {
            var once = Play(end, () => end);
            AssertNothingIsLost(once);
            var random = new Random(5);
            foreach (var step in new Func<long>[] { () => 1000, () => 60_000, () => 1_440_000, () => random.NextInt64(1, HourMs) })
                Assert.Equal(once.StateHash(), Play(end, step).StateHash());
        }
    }

    [Fact]
    public void Everything_is_harvested_and_brought_home()
    {
        var farm = Play(24 * HourMs, () => HourMs);
        Assert.All(farm.Vehicles, v => Assert.Empty(v.Steps));
        Assert.Equal(farm.Field(Ripe)!.Pixels.Pixels.PixelCount * GramsPerPixel, farm.BinSite.Grain.Grams);
    }

    [Fact]
    public void A_copy_and_a_reloaded_save_go_on_the_same_way_at_any_time()
    {
        var seen = new HashSet<string>();
        for (var atMs = HourMs / 6 + 1; atMs < 4 * HourMs; atMs += 151_515)
        {
            var farm = Play(atMs, () => atMs);
            foreach (var vehicle in farm.Vehicles) seen.Add($"{vehicle.Activity.GetType().Name} {(vehicle.Activity as Standing)?.Reason} {(vehicle.Activity as Driving)?.ToTrailer is not null}");
            var before = farm.StateHash();
            var copy = farm.Copy();
            var reloaded = SaveTestFarms.Reloaded(Map(), farm);
            Assert.Equal(before, copy.StateHash());
            copy.AdvanceTo(8 * HourMs);
            reloaded.AdvanceTo(8 * HourMs);
            Assert.Equal(before, farm.StateHash());
            farm.AdvanceTo(8 * HourMs);
            Assert.Equal(farm.StateHash(), copy.StateHash());
            Assert.Equal(farm.StateHash(), reloaded.StateHash());
            AssertNothingIsLost(copy);
        }
        // The times would be useless if they missed what they are for.
        Assert.Contains("Emptying  False", seen);
        Assert.Contains("Driving  True", seen);
        Assert.Contains("Standing TrailerNotFull False", seen);
        Assert.Contains("Standing Blocked False", seen);
    }

    [Fact]
    public void The_forecast_counts_emptying_into_a_trailer_as_work()
    {
        var farm = Play(HourMs / 6 + 1, () => HourMs);
        var forecast = Forecast.Run(farm.Copy());
        foreach (var combine in farm.Vehicles.Take(2))
        {
            var entries = forecast.Of(combine.Id);
            Assert.DoesNotContain(entries, e => e.Kind is ForecastKind.Empty);
            Assert.Equal(0, entries.Last(e => e.Kind == ForecastKind.Work).After.GrainGrams);
            // Every entry goes on where the one before ends.
            Assert.All(entries.Skip(1).Zip(entries), p => Assert.Equal(p.Second.EndMs, p.First.StartMs));
        }
    }
}
