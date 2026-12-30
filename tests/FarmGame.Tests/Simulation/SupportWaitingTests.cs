using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using FarmGame.Tests.Saves;
using static FarmGame.Tests.Simulation.FarmSimulationTests;
using static FarmGame.Tests.Simulation.GrainTests;
using static FarmGame.Tests.Simulation.TrailerTests;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Simulation;

/// <summary>Where support vehicles wait, and the gap that the job behind a supported harvest leaves (07, Support jobs and Following).</summary>
public sealed class SupportWaitingTests
{
    private static readonly JobId Harvest = new(1), Chase = new(2);
    private static readonly VehicleId Chaser = Drill;
    private static readonly FieldId Near = new(1), Far = new(2);

    private static void Support(FarmSimulation farm, VehicleId tractor, ImplementId trailer, FieldId field)
    {
        Do(farm, new AddAttachImplement(tractor, trailer, Hitch));
        Do(farm, new AddSupportJob(tractor, field, Harvest));
    }

    private static void AddChaser(FarmSimulation farm, FieldId field)
    {
        Do(farm, new AddAttachImplement(Chaser, CultivatorImplement, Hitch));
        Do(farm, new AddJob(Chaser, field, JobStart.Following));
    }

    private static FarmSimulation Chased(int combines, int tractors, PrototypeConfig? config = null)
    {
        var farm = new FarmSimulation(Map(), config ?? LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        if (combines > 1) Do(farm, new JoinJob(Combine2, Ripe, Harvest));
        AddChaser(farm, Ripe);
        Support(farm, Tractor, Trailer1, Ripe);
        if (tractors > 1) Support(farm, Tractor2, Trailer2, Ripe);
        return farm;
    }

    /// <summary>The ripe field lies behind the near one, which has the only way in.</summary>
    private static FarmSimulation Landlocked()
    {
        var definition = new MapDefinition
        {
            Name = "Test",
            Image = "map.png",
            MetresPerPixel = 1,
            Fields = ValueList.Of(Field(1, "Near", Rect(10, 20, 210, 220)), Field(2, "Far", Rect(10, 220, 210, 420))),
            RoadNodes = ValueList.Of(Node(1, 5, 20), Node(2, 300, 20)),
            RoadSegments = ValueList.Of(Segment(1, 1, 2)),
            Farmyards = ValueList.Of(Farmyard(1, "Yard", 1, 5, 20)),
        };
        var map = CheckAndAssert(definition);
        var farm = new FarmSimulation(map, LargerConfig with { StartCovers = ValueList.Of(GroundCover.RipeCrop, GroundCover.Stubble) });
        Do(farm, new AddJob(Combine, Far));
        return farm;
    }

    /// <summary>
    /// The harvest of the far field starts along its top edge, at the near field. The farmyard is at the bottom edge, where
    /// the far field has a road.
    /// </summary>
    private static FarmSimulation HarvestedFromBehind(bool hasRoadToNear)
    {
        var definition = new MapDefinition
        {
            Name = "Test",
            Image = "map.png",
            MetresPerPixel = 1,
            Fields = ValueList.Of(Field(1, "Near", Rect(60, 20, 460, 220)), Field(2, "Far", Rect(60, 220, 460, 420))),
            RoadNodes = ValueList.Of(Node(1, 5, 420), Node(2, 480, 420), Node(3, 5, 20), Node(4, 480, 20)),
            RoadSegments = hasRoadToNear ? ValueList.Of(Segment(1, 1, 2), Segment(2, 1, 3), Segment(3, 3, 4)) : ValueList.Of(Segment(1, 1, 2)),
            Farmyards = ValueList.Of(Farmyard(1, "Yard", 1, 5, 420)),
        };
        var map = Check(definition, 490, 440);
        Assert.Empty(map.Problems);
        var farm = new FarmSimulation(map, LargerConfig with { StartCovers = ValueList.Of(GroundCover.RipeCrop, GroundCover.Stubble) });
        Do(farm, new AddJob(Combine, Far));
        return farm;
    }

    private static CheckedMap CheckAndAssert(MapDefinition definition)
    {
        var map = Check(definition, 310, 440);
        Assert.Empty(map.Problems);
        return map;
    }

    private static bool IsDone(FarmSimulation farm) => farm.Vehicles.All(v => v.Steps.Count == 0);

    private static GroundCover CoverUnder(FarmSimulation farm, Vehicle vehicle) =>
        farm.Ground.Cells[(int)vehicle.PoseAt(farm.NowMs).YPx * farm.World.WidthPx + (int)vehicle.PoseAt(farm.NowMs).XPx];

    private static bool Waits(Vehicle vehicle) => vehicle.Activity is Standing { Reason: WaitReason.NothingToCollect };

    [Fact]
    public void Without_anybody_behind_the_tractor_waits_where_it_emptied_the_combine()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        Support(farm, Tractor, Trailer1, Ripe);
        var tractor = farm.Vehicles[2];
        AdvanceUntil(farm, () => tractor.Activity is Standing { Reason: WaitReason.Collecting });
        var spot = tractor.PoseAt(farm.NowMs);
        AdvanceUntil(farm, () => Waits(tractor));
        farm.AdvanceTo(farm.NowMs + 5 * 60_000);
        Assert.True(Waits(tractor));
        Assert.Equal(spot, tractor.PoseAt(farm.NowMs));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    [InlineData(2, 2)]
    public void Tractors_never_wait_on_ground_the_job_behind_has_worked(int combines, int tractors)
    {
        var farm = Chased(combines, tractors);
        var waitedOnField = false;
        AdvanceUntil(farm, () =>
        {
            AssertNothingIsLost(farm);
            foreach (var tractor in farm.Vehicles.Skip(2).Take(2).Where(v => Waits(v) && v.StandsAt is not null))
            {
                waitedOnField = true;
                Assert.Equal(GroundCover.Stubble, CoverUnder(farm, tractor));
            }
            Assert.False(farm.Vehicles[4].Activity is Standing { Reason: WaitReason.Blocked } blocked && farm.NowMs - blocked.StartMs > 3 * 60_000);
            return IsDone(farm);
        });
        // A single tractor has no time to wait between two combines.
        Assert.True(waitedOnField || tractors < combines);
        Assert.Empty(farm.Alerts);
        Assert.Equal(farm.Field(Ripe)!.Pixels.Pixels.PixelCount * GramsPerPixel, farm.BinSite.Grain.Grams);
        var counts = new int[Enum.GetValues<GroundCover>().Length];
        farm.Ground.CountCovers(farm.Field(Ripe)!.Pixels.Pixels, counts);
        Assert.Equal(farm.Field(Ripe)!.Pixels.Pixels.PixelCount, counts[(int)GroundCover.Cultivated]);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(4)]
    [InlineData(8)]
    public void The_job_behind_stays_back_until_the_harvest_is_done(double chaserWidthMetres)
    {
        var config = LargerConfig;
        var farm = Chased(1, 1, config with
        {
            ImplementTypes = config.ImplementTypes.Select(t => t.Id.Value == "cultivator" ? t with { Work = t.Work! with { WorkingWidthMetres = chaserWidthMetres } } : t).ToValueList(),
        });
        var field = farm.Field(Ripe)!;
        var gap = 4 * 9 * field.Lines.UnitsPerMetre;
        long claimedTo = long.MinValue, chasedMs = 0;
        AdvanceUntil(farm, () =>
        {
            if (field.Job(Harvest) is { } harvest && field.Passes.FirstOrDefault(p => p.Job.Id == Chase) is { } pass && farm.Vehicles[2].Steps[0] is SupportJob)
            {
                if (pass.Claimed.AcrossTo != claimedTo) Assert.True(harvest.FinishedTo == long.MaxValue || pass.Claimed.AcrossTo <= harvest.FinishedTo - gap);
                claimedTo = pass.Claimed.AcrossTo;
                chasedMs += 10_000;
            }
            return IsDone(farm);
        });
        Assert.NotEqual(0, chasedMs);
        Assert.Empty(field.Jobs);
    }

    /// <summary>A tractor right behind a combine, without support.</summary>
    private static FarmSimulation ChasedClosely()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        AddChaser(farm, Ripe);
        AdvanceUntil(farm, () => farm.Field(Ripe)!.Passes.Count == 2);
        return farm;
    }

    private static FarmSimulation SupportedLate()
    {
        var farm = ChasedClosely();
        Support(farm, Tractor, Trailer1, Ripe);
        return farm;
    }

    [Fact]
    public void The_gap_opens_and_closes_with_the_support()
    {
        var farm = ChasedClosely();
        var field = farm.Field(Ripe)!;
        long ReadyBehind() => field.Job(Harvest)!.FinishedTo - field.ReadyTo(field.Job(Chase)!);
        Assert.Equal(0, ReadyBehind());
        Support(farm, Tractor, Trailer1, Ripe);
        AdvanceUntil(farm, () => farm.Vehicles[2].Steps[0] is SupportJob);
        Assert.Equal((long)(36 * field.Lines.UnitsPerMetre), ReadyBehind());
        AdvanceUntil(farm, () => farm.Vehicles[4].Activity is Standing { Reason: WaitReason.OtherWorkFirst });
        Do(farm, new RemoveStep(Tractor, farm.Vehicles[2].Steps[0].Id));
        Assert.Equal(0, ReadyBehind());
        Assert.IsNotType<Standing>(farm.Vehicles[4].Activity);
    }

    [Fact]
    public void A_tractor_that_comes_late_keeps_off_worked_ground_too()
    {
        var farm = SupportedLate();
        var tractor = farm.Vehicles[2];
        AdvanceUntil(farm, () =>
        {
            Assert.False(Waits(tractor) && tractor.StandsAt is not null && CoverUnder(farm, tractor) != GroundCover.Stubble);
            return IsDone(farm);
        });
        Assert.DoesNotContain(farm.Alerts, a => a.Kind == AlertKind.Blocked);
    }

    [Fact]
    public void The_job_behind_goes_on_when_the_last_combine_leaves()
    {
        var farm = SupportedLate();
        AdvanceUntil(farm, () => farm.Vehicles[4].Activity is Standing { Reason: WaitReason.OtherWorkFirst });
        Do(farm, new RemoveStep(Combine, farm.Vehicles[0].Steps[0].Id));
        Assert.IsNotType<Standing>(farm.Vehicles[4].Activity);
    }

    [Fact]
    public void A_tractor_waits_in_the_next_field_if_that_has_the_way_in()
    {
        var farm = Landlocked();
        Support(farm, Tractor, Trailer1, Far);
        var tractor = farm.Vehicles[2];
        AdvanceUntil(farm, () => Waits(tractor));
        Assert.Equal(Near, tractor.StandsAt!.Field);
        // Right by the edge.
        Assert.InRange(tractor.StandsAt.Pose.YPx, 200, 220);

        // Work there makes it move once somebody claims the ground, and nobody is held up for long.
        Do(farm, new AddAttachImplement(Chaser, CultivatorImplement, Hitch));
        Do(farm, new AddJob(Chaser, Near));
        AdvanceUntil(farm, () => IsDone(farm));
        Assert.Empty(farm.Alerts);
        Assert.Equal(farm.Field(Far)!.Pixels.Pixels.PixelCount * GramsPerPixel, farm.BinSite.Grain.Grams);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_tractor_waits_by_the_side_that_is_harvested(bool hasStarted)
    {
        var farm = HarvestedFromBehind(hasRoadToNear: true);
        if (hasStarted) AdvanceUntil(farm, () => farm.Vehicles[0].Activity is Working);
        Support(farm, Tractor, Trailer1, Far);
        var tractor = farm.Vehicles[2];
        AdvanceUntil(farm, () => Waits(tractor));
        Assert.Equal(Near, tractor.StandsAt!.Field);
        Assert.InRange(tractor.StandsAt.Pose.YPx, 200, 220);
    }

    [Fact]
    public void A_tractor_waits_outside_when_the_way_to_the_harvest_goes_on_inside_the_field()
    {
        var farm = HarvestedFromBehind(hasRoadToNear: false);
        Support(farm, Tractor, Trailer1, Far);
        var tractor = farm.Vehicles[2];
        AdvanceUntil(farm, () => Waits(tractor));
        Assert.Null(tractor.StandsAt);
        Assert.Equal(420, tractor.PoseAt(farm.NowMs).YPx, 1);
        Assert.InRange(tractor.PoseAt(farm.NowMs).XPx, 50, 470);
    }

    [Fact]
    public void After_the_farmyard_a_tractor_waits_on_harvested_ground()
    {
        var farm = Landlocked();
        Support(farm, Tractor, Trailer1, Far);
        var tractor = farm.Vehicles[2];
        AdvanceUntil(farm, () => tractor.IsHauling);
        AdvanceUntil(farm, () => Waits(tractor));
        Assert.Equal(Far, tractor.StandsAt!.Field);
        Assert.Equal(GroundCover.Stubble, CoverUnder(farm, tractor));
    }

    [Fact]
    public void A_tractor_on_its_way_to_wait_goes_straight_to_a_combine_that_needs_it()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        AdvanceUntil(farm, () => farm.Vehicles[0].Activity is Standing { Reason: WaitReason.TankFull });
        var waited = false;
        farm.ActivityBegan = v => waited |= Waits(v);
        Support(farm, Tractor, Trailer1, Ripe);
        AdvanceUntil(farm, () => farm.Vehicles[0].Activity is Emptying);
        Assert.False(waited);
    }

    [Fact]
    public void A_tractor_keeps_out_of_a_next_field_with_a_job()
    {
        var farm = Landlocked();
        Do(farm, new AddAttachImplement(Chaser, CultivatorImplement, Hitch));
        // The job stays queued behind the wait.
        Do(farm, new AddWaitUntil(Chaser, 50 * HourMs));
        Do(farm, new AddJob(Chaser, Near));
        Support(farm, Tractor, Trailer1, Far);
        var tractor = farm.Vehicles[2];
        AdvanceUntil(farm, () => Waits(tractor));
        // Nothing is cut yet.
        Assert.Null(tractor.StandsAt);
        AdvanceUntil(farm, () => tractor.IsHauling);
        AdvanceUntil(farm, () => Waits(tractor) || tractor.Meets is not null);
        Assert.False(tractor.StandsAt?.Field == Near);
        AdvanceUntil(farm, () => farm.Vehicles[2].Steps.Count == 0);
    }

    [Fact]
    public void Where_the_player_sent_it_a_tractor_stays_in_the_way()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        Do(farm, new AddAttachImplement(Tractor, Trailer1, Hitch));
        Do(farm, new AddDriveToSpot(Tractor, Ripe, 605.5, 120.5));
        Do(farm, new AddSupportJob(Tractor, Ripe, Harvest));
        AdvanceUntil(farm, () => farm.Vehicles[0].Activity is Standing { Reason: WaitReason.Blocked });
        farm.AdvanceTo(farm.NowMs + HourMs);
        Assert.IsType<Standing>(farm.Vehicles[0].Activity);
        var pose = farm.Vehicles[2].StandsAt!.Pose;
        Assert.Equal((605.5, 120.5), (pose.XPx, pose.YPx));
        Assert.Contains(farm.Alerts, a => a.Kind == AlertKind.Blocked);
    }

    private static FarmSimulation Play(long endMs, Func<long> step)
    {
        var farm = Chased(2, 2);
        while (farm.NowMs < endMs) farm.AdvanceTo(Math.Min(endMs, farm.NowMs + step()));
        return farm;
    }

    [Fact]
    public void Speed_doesnt_change_the_result()
    {
        foreach (var end in new[] { HourMs / 2 + 123_456, HourMs + 5, 12 * HourMs })
        {
            var once = Play(end, () => end).StateHash();
            var random = new Random(5);
            foreach (var step in new Func<long>[] { () => 1000, () => 1_440_000, () => random.NextInt64(1, HourMs) })
                Assert.Equal(once, Play(end, step).StateHash());
        }
    }

    [Fact]
    public void A_copy_and_a_reloaded_save_go_on_the_same_way_at_any_time()
    {
        var farm = Play(1, () => 1);
        while (!IsDone(farm))
        {
            var copy = farm.Copy();
            var reloaded = SaveTestFarms.Reloaded(Map(), farm);
            Assert.Equal(farm.StateHash(), copy.StateHash());
            farm.AdvanceTo(farm.NowMs + 101_515);
            copy.AdvanceTo(farm.NowMs);
            Assert.Equal(farm.StateHash(), copy.StateHash());
            reloaded.AdvanceTo(farm.NowMs);
            Assert.Equal(farm.StateHash(), reloaded.StateHash());
        }
    }

    [Fact]
    public void What_happens_is_what_was_forecast()
    {
        var farm = Chased(2, 2);
        var expected = Forecast.Run(farm.Copy());
        var ends = farm.Vehicles.Select(v => expected.Of(v.Id)[^1].EndMs!.Value).ToList();
        for (var i = 0; i < ends.Count; i++)
        {
            var (vehicle, copy) = (farm.Vehicles[i].Id, farm.Copy());
            copy.AdvanceTo(ends[i] - 1);
            Assert.IsNotType<Standing>(copy.Vehicle(vehicle).Activity);
            copy.AdvanceTo(ends[i]);
            Assert.True(copy.Vehicle(vehicle).Activity is Standing { Step: null });
        }
    }
}
