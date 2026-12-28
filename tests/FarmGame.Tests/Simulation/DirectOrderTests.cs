using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using static FarmGame.Tests.Simulation.FarmSimulationTests;
using static FarmGame.Tests.Simulation.GrainTests;
using static FarmGame.Tests.Simulation.TrailerTests;

namespace FarmGame.Tests.Simulation;

/// <summary>Direct orders in front of the plan, and detaching away from the farmyard (07, Queue and jobs and Implements).</summary>
public sealed class DirectOrderTests
{
    private const long MinuteMs = 60_000;

    private static readonly FieldId Cultivated = new(1), Young = new(3);

    private readonly FarmSimulation _farm = new(Map(), Config);

    private Vehicle Tractor1 => _farm.Vehicles[2];

    private void Do(Command command) => GrainTests.Do(_farm, command);

    private void AdvanceUntil(Func<bool> isSo) => GrainTests.AdvanceUntil(_farm, isSo);

    private void Attach(VehicleId vehicle, ImplementId implement, MountPlace place)
    {
        Do(new AddAttachImplement(vehicle, implement, place));
        AdvanceUntil(() => _farm.HolderOf(implement)?.Id == vehicle);
    }

    /// <summary>Tractor 1 cultivates the ripe field, with a drive home planned after that.</summary>
    private void StartPlan()
    {
        Attach(Cultivator, CultivatorImplement, Hitch);
        Do(new AddJob(Cultivator, Ripe));
        Do(new AddDriveToFarmyard(Cultivator));
        AdvanceUntil(() => Tractor1.Activity is Working);
        _farm.AdvanceTo(_farm.NowMs + 5 * MinuteMs);
    }

    private bool IsAll(FieldId field, GroundCover cover)
    {
        var counts = new int[Enum.GetValues<GroundCover>().Length];
        _farm.Ground.CountCovers(_farm.Field(field)!.Pixels.Pixels, counts);
        return counts[(int)cover] == _farm.Field(field)!.Pixels.Pixels.PixelCount;
    }

    private static Command SpotOn(FieldId field, double x, QueuePlace at) => new AddDriveToSpot(Cultivator, field, x, 100) { At = at };

    [Fact]
    public void A_direct_order_breaks_off_the_plan_which_goes_on_after_it()
    {
        StartPlan();
        var plan = Tractor1.Steps.Select(s => s.Id).ToList();
        Do(SpotOn(Ripe, 550, QueuePlace.Now));
        Assert.IsType<DriveToSpot>(Tractor1.Activity.Step);
        Assert.Equal(1, Tractor1.DirectCount);
        Assert.Equal(plan, Tractor1.Steps.Skip(1).Select(s => s.Id));
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Cultivated));
        Assert.NotNull(Tractor1.ParkedIn);
    }

    [Fact]
    public void A_new_direct_order_replaces_the_others_and_never_the_plan()
    {
        StartPlan();
        Do(SpotOn(Ripe, 550, QueuePlace.Now));
        Do(SpotOn(Ripe, 560, QueuePlace.AfterDirect));
        Do(SpotOn(Ripe, 570, QueuePlace.AfterDirect));
        Assert.Equal([550, 560, 570], Tractor1.Steps.OfType<DriveToSpot>().Select(s => s.XPx));
        Do(SpotOn(Ripe, 580, QueuePlace.Now));
        Assert.Equal(580, Assert.IsType<DriveToSpot>(Tractor1.Steps[0]).XPx);
        Assert.Equal((1, 3), (Tractor1.DirectCount, Tractor1.Steps.Count));
    }

    [Fact]
    public void Steps_go_where_they_are_told_in_the_plan()
    {
        StartPlan();
        Do(SpotOn(Ripe, 550, QueuePlace.Now));
        Do(SpotOn(Ripe, 560, new QueuePlace.InPlan(1)));
        Assert.Equal([typeof(DriveToSpot), typeof(WorkField), typeof(DriveToSpot), typeof(DriveToFarmyard)], Tractor1.Steps.Select(s => s.GetType()));
        Assert.Equal(1, Tractor1.DirectCount);
        Assert.Equal("The plan has no place 4.", _farm.Apply(SpotOn(Ripe, 570, new QueuePlace.InPlan(4))));
        Assert.Equal("The plan has no place -1.", _farm.Apply(SpotOn(Ripe, 570, new QueuePlace.InPlan(-1))));
    }

    [Fact]
    public void Moving_a_step_across_the_plans_start_changes_what_it_is()
    {
        Do(SpotOn(Ripe, 550, QueuePlace.Now));
        Do(SpotOn(Ripe, 560, QueuePlace.EndOfPlan));
        Do(SpotOn(Ripe, 570, QueuePlace.EndOfPlan));
        Do(new MoveStep(Cultivator, Tractor1.Steps[2].Id, 0));
        Assert.Equal(2, Tractor1.DirectCount);
        Do(new MoveStep(Cultivator, Tractor1.Steps[0].Id, 2));
        Assert.Equal(1, Tractor1.DirectCount);
        Do(new MoveStep(Cultivator, Tractor1.Steps[0].Id, 0));
        Assert.Equal(1, Tractor1.DirectCount);
        Do(new RemoveStep(Cultivator, Tractor1.Steps[0].Id));
        Assert.Equal((0, 2), (Tractor1.DirectCount, Tractor1.Steps.Count));
    }

    [Fact]
    public void Clearing_the_plan_leaves_direct_orders()
    {
        Assert.Equal("Tractor 1 has no plan.", _farm.Apply(new ClearPlan(Cultivator)));
        StartPlan();
        Do(SpotOn(Ripe, 550, QueuePlace.Now));
        Do(new ClearPlan(Cultivator));
        Assert.IsType<DriveToSpot>(Assert.Single(Tractor1.Steps));
        // The ground that is left stays in the job.
        Assert.Single(_farm.AbandonedJobs());
    }

    private void DoAll(IEnumerable<Command> commands)
    {
        foreach (var command in commands) Do(command);
    }

    private void AssertFree(Vehicle vehicle)
    {
        Assert.NotNull(vehicle.ParkedIn);
        Assert.Empty(vehicle.Steps);
        Assert.Empty(vehicle.Mounted.Items);
        Assert.True(vehicle.Tank is null or { Grams: 0 });
        Assert.All(_farm.Implements, i => Assert.True(i.Load is null or { Grams: 0 }));
    }

    [Fact]
    public void Detaching_all_leaves_everything_in_the_farmyard_and_keeps_the_plan()
    {
        Attach(Cultivator, Harrow, Rear);
        Attach(Cultivator, DrillImplement, OnHarrow);
        Do(new AddJob(Cultivator, Ripe));
        AdvanceUntil(() => Tractor1.Activity is Working);
        // The drill comes off with the harrow.
        Assert.Equal(Harrow, Assert.IsType<AddDetachImplement>(Assert.Single(CombinedOrders.DetachAll(Tractor1, QueuePlace.Now))).Implement);
        DoAll(CombinedOrders.DetachAll(Tractor1, QueuePlace.Now));
        AdvanceUntil(() => Tractor1.Mounted.Items.Count == 0);
        Assert.NotNull(Tractor1.ParkedIn);
        Assert.IsType<WorkField>(Assert.Single(Tractor1.Steps));
    }

    [Fact]
    public void Detaching_all_after_other_direct_orders_counts_what_they_change()
    {
        Attach(Cultivator, Harrow, Rear);
        Do(new AddAttachImplement(Cultivator, FrontCultivator, new MountPlace(MountPoint.FrontThreePoint)) { At = QueuePlace.Now });
        DoAll(CombinedOrders.DetachAll(Tractor1, QueuePlace.AfterDirect));
        Assert.Equal([FrontCultivator, Harrow], Tractor1.Steps.OfType<DetachImplement>().Select(s => s.Implement));
        Assert.Equal((3, 3), (Tractor1.DirectCount, Tractor1.Steps.Count));
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.Empty(Tractor1.Mounted.Items);
    }

    [Fact]
    public void Detaching_all_in_the_plan_goes_where_it_was_added()
    {
        Attach(Cultivator, Harrow, Rear);
        Do(new AddAttachImplement(Cultivator, FrontCultivator, new MountPlace(MountPoint.FrontThreePoint)));
        Do(new AddDriveToFarmyard(Cultivator));
        DoAll(CombinedOrders.DetachAll(Tractor1, new QueuePlace.InPlan(1)));
        Assert.Equal(0, Tractor1.DirectCount);
        Assert.Collection(Tractor1.Steps,
            s => Assert.IsType<AttachImplement>(s),
            s => Assert.Equal(FrontCultivator, Assert.IsType<DetachImplement>(s).Implement),
            s => Assert.Equal(Harrow, Assert.IsType<DetachImplement>(s).Implement),
            s => Assert.IsType<DriveToFarmyard>(s));
    }

    [Fact]
    public void Freeing_up_a_tractor_clears_its_queue_and_brings_it_home_bare()
    {
        StartPlan();
        Do(SpotOn(Ripe, 550, QueuePlace.Now));
        DoAll(CombinedOrders.FreeUp(Tractor1));
        Assert.False(Tractor1.HasPlan);
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        AssertFree(Tractor1);
        // It is free already, so there is nothing to do.
        DoAll(CombinedOrders.FreeUp(Tractor1));
        AssertFree(Tractor1);
    }

    [Fact]
    public void Freeing_up_a_parked_tractor_works_though_its_plan_would_be_done_at_once()
    {
        Attach(Cultivator, CultivatorImplement, Hitch);
        Do(new AddWaitUntil(Cultivator, _farm.NowMs + HourMs) { At = QueuePlace.Now });
        Do(new AddDriveToFarmyard(Cultivator));
        DoAll(CombinedOrders.FreeUp(Tractor1));
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        AssertFree(Tractor1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    [InlineData(20)]
    public void Freeing_up_a_combine_brings_its_grain_home_whenever_it_is_stopped(int minutes)
    {
        var combine = _farm.Vehicles[0];
        Do(new AddJob(Combine, Ripe));
        AdvanceUntil(() => combine.Activity is Working);
        _farm.AdvanceTo(_farm.NowMs + minutes * MinuteMs);
        DoAll(CombinedOrders.FreeUp(combine));
        AdvanceUntil(() => combine.Steps.Count == 0);
        AssertFree(combine);
        Assert.NotEqual(0, _farm.FarmyardGrain.Grams);
        AssertNothingIsLost(_farm);
    }

    [Fact]
    public void Planned_work_doesnt_start_with_other_implements_until_the_player_says_so()
    {
        StartPlan();
        Do(new AddAttachImplement(Cultivator, Cultivator2Implement, Hitch) { At = QueuePlace.Now });
        Assert.Contains(Forecast.Run(_farm.Copy()).Of(Cultivator), e => e is { Reason: WaitReason.ImplementsChanged, EndMs: null });
        AdvanceUntil(() => Tractor1.Activity is Standing { Reason: WaitReason.ImplementsChanged });
        _farm.AdvanceTo(_farm.NowMs + HourMs);
        Assert.False(IsAll(Ripe, GroundCover.Cultivated));

        Do(new ContinuePlan(Cultivator));
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Cultivated));
        Assert.Equal("Tractor 1 already goes on with its plan.", _farm.Apply(new ContinuePlan(Cultivator)));
    }

    [Fact]
    public void Planned_work_goes_on_by_itself_once_the_implements_are_back()
    {
        StartPlan();
        Do(new AddAttachImplement(Cultivator, Cultivator2Implement, Hitch) { At = QueuePlace.Now });
        AdvanceUntil(() => Tractor1.Activity is Standing { Reason: WaitReason.ImplementsChanged });
        Do(new AddAttachImplement(Cultivator, CultivatorImplement, Hitch) { At = QueuePlace.Now });
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Cultivated));
    }

    [Fact]
    public void Only_implements_that_would_work_matter()
    {
        StartPlan();
        Do(new AddAttachImplement(Cultivator, FrontCultivator, Front) { At = QueuePlace.Now });
        AdvanceUntil(() => Tractor1.Activity is Standing { Reason: WaitReason.ImplementsChanged });
        Do(new SwitchImplement(Cultivator, Tractor1.Steps[0].Id, FrontCultivator, false));
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Cultivated));
    }

    [Fact]
    public void Work_planned_with_a_change_of_implements_after_a_direct_order_starts()
    {
        StartPlan();
        Do(new AddAttachImplement(Cultivator, Cultivator2Implement, Hitch) { At = QueuePlace.Now });
        // Both the work added later and the work behind a change in the plan are meant as they are now.
        Do(new AddJob(Cultivator, Young));
        Do(new AddAttachImplement(Cultivator, FrontCultivator, Front) { At = new QueuePlace.InPlan(0) });
        Assert.All(Tractor1.Steps.OfType<WorkField>(), w => Assert.Null(w.PlannedWith));
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Cultivated));
    }

    [Fact]
    public void Continuing_doesnt_disturb_work_under_way()
    {
        StartPlan();
        Do(new AddJob(Cultivator, Young));
        Do(SpotOn(Ripe, 550, QueuePlace.Now));
        AdvanceUntil(() => Tractor1.Activity is Working);
        var working = Tractor1.Activity;
        Do(new ContinuePlan(Cultivator));
        Assert.Same(working, Tractor1.Activity);
    }

    [Fact]
    public void An_implement_detached_during_work_stays_there_and_can_be_fetched()
    {
        StartPlan();
        Assert.IsType<Working>(Tractor1.Activity);
        var pose = Tractor1.PoseAt(_farm.NowMs);
        Do(new AddDetachInPlace(Cultivator, CultivatorImplement) { At = QueuePlace.Now });
        var startMs = _farm.NowMs;
        _farm.AdvanceTo(startMs + 5 * MinuteMs - 1);
        Assert.Equal((pose.XPx, pose.YPx), (Tractor1.StandsAt!.Pose.XPx, Tractor1.StandsAt.Pose.YPx));
        Assert.True(Tractor1.Mounted.Has(CultivatorImplement));
        _farm.AdvanceTo(startMs + 5 * MinuteMs);
        Assert.Empty(Tractor1.Mounted.Items);
        var left = _farm.Implement(CultivatorImplement)!;
        Assert.Equal((Ripe, pose.XPx, pose.YPx), (left.LeftAt!.Field, left.LeftAt.Pose.XPx, left.LeftAt.Pose.YPx));
        Assert.Null(_farm.FarmyardOf(left));

        Do(new AddAttachImplement(Cultivator2, CultivatorImplement, Hitch));
        AdvanceUntil(() => _farm.Vehicles[3].Activity is ChangingImplement);
        Assert.Equal(5 * MinuteMs, ((ChangingImplement)_farm.Vehicles[3].Activity).EndMs - _farm.Vehicles[3].Activity.StartMs);
        AdvanceUntil(() => _farm.HolderOf(CultivatorImplement)?.Id == Cultivator2);
        Assert.Null(left.LeftAt);
    }

    [Fact]
    public void An_order_during_detaching_leaves_the_implement_on()
    {
        StartPlan();
        Do(new AddDetachInPlace(Cultivator, CultivatorImplement) { At = QueuePlace.Now });
        _farm.AdvanceTo(_farm.NowMs + MinuteMs);
        Do(SpotOn(Ripe, 550, QueuePlace.Now));
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.True(Tractor1.Mounted.Has(CultivatorImplement));
        Assert.Null(_farm.Implement(CultivatorImplement)!.LeftAt);
    }

    [Fact]
    public void An_implement_left_on_a_field_blocks_work_until_it_is_fetched()
    {
        Attach(Cultivator, CultivatorImplement, Hitch);
        Do(new AddLeaveImplement(Cultivator, CultivatorImplement, Ripe, 565, 120));
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Do(new AddJob(Combine, Ripe));
        AdvanceUntil(() => _farm.Vehicles[0].Activity is Standing { Reason: WaitReason.Blocked });
        Do(new AddAttachImplement(Cultivator, CultivatorImplement, Hitch));
        AdvanceUntil(() => _farm.Vehicles[0].Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Stubble));
    }

    [Fact]
    public void What_is_attached_to_an_implement_is_left_with_it_and_each_can_be_fetched()
    {
        Attach(Cultivator, Harrow, Rear);
        Attach(Cultivator, DrillImplement, OnHarrow);
        Do(new AddLeaveImplement(Cultivator, Harrow, Ripe, 565, 120));
        AdvanceUntil(() => Tractor1.Mounted.Items.Count == 0);
        Assert.Equal(_farm.Implement(Harrow)!.LeftAt, _farm.Implement(DrillImplement)!.LeftAt);
        Assert.NotNull(_farm.Implement(Harrow)!.LeftAt);
        Do(new AddAttachImplement(Drill, DrillImplement, Rear));
        AdvanceUntil(() => _farm.HolderOf(DrillImplement)?.Id == Drill);
        Assert.NotNull(_farm.Implement(Harrow)!.LeftAt);
    }

    [Fact]
    public void In_the_farmyard_an_implement_detached_on_the_spot_is_kept_there()
    {
        Attach(Cultivator, CultivatorImplement, Hitch);
        Do(new AddDetachInPlace(Cultivator, CultivatorImplement) { At = QueuePlace.Now });
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.Same(_farm.Farmyards[0], _farm.FarmyardOf(_farm.Implement(CultivatorImplement)!));
    }

    [Fact]
    public void Nothing_is_detached_on_a_road()
    {
        Attach(Cultivator, CultivatorImplement, Hitch);
        Do(new AddJob(Cultivator, Ripe));
        _farm.AdvanceTo(_farm.NowMs + 10_000);
        Assert.IsType<Driving>(Tractor1.Activity);
        var before = _farm.StateHash();
        Assert.Equal("Tractor 1 is on a road.", _farm.Apply(new AddDetachInPlace(Cultivator, CultivatorImplement) { At = QueuePlace.Now }));
        Assert.Equal("Tractor 1 won't have Seed drill 1 then.", _farm.Apply(new AddDetachInPlace(Cultivator, DrillImplement) { At = QueuePlace.Now }));
        Assert.Equal(before, _farm.StateHash());

        // After the work it stands beside the field, on the road.
        Do(new AddWaitUntil(Cultivator, _farm.NowMs + 48 * HourMs));
        Do(new AddDetachInPlace(Cultivator, CultivatorImplement));
        AdvanceUntil(() => Tractor1.Activity is Standing { Reason: WaitReason.OnRoad });
        Assert.True(Tractor1.Mounted.Has(CultivatorImplement));
    }

    [Fact]
    public void Nobody_empties_into_a_trailer_while_it_is_being_attached()
    {
        var farm = TwoCombinesUnderWay();
        var spot = CutSpot(farm);
        GrainTests.Do(farm, new AddAttachImplement(Tractor, Trailer1, Hitch));
        GrainTests.Do(farm, new AddLeaveImplement(Tractor, Trailer1, Ripe, spot.X, spot.Y));
        GrainTests.AdvanceUntil(farm, () => farm.Implement(Trailer1)!.LeftAt is not null);
        GrainTests.Do(farm, new AddAttachImplement(Tractor2, Trailer1, Hitch));
        GrainTests.Do(farm, new AddEmptyAtFarmyard(Tractor2));
        var sawIt = false;
        while (farm.Vehicles[3].Steps.Count > 0)
        {
            Assert.True(farm.NowMs < 24 * HourMs, "It never happened.");
            farm.AdvanceTo(farm.NowMs + 1000);
            if (farm.Vehicles[3].Activity is not ChangingImplement change || farm.Vehicles[3].StandsAt is null) continue;
            sawIt = true;
            Assert.Equal(30_000, change.EndMs - change.StartMs);
            Assert.DoesNotContain(farm.Vehicles, v => v.Activity is Emptying { Into: not null });
        }
        Assert.True(sawIt);
        AssertNothingIsLost(farm);
    }

    /// <summary>Two combines and three tractors whose plans are interrupted in every way there is.</summary>
    private static FarmSimulation Play(long endMs, Func<long> step)
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        var (x, y) = (565.5, 120.5);
        (long AtMs, Command Command)[] game =
        [
            (0, new AddJob(Combine, Ripe)),
            (0, new JoinJob(Combine2, Ripe, new JobId(1))),
            (0, new AddAttachImplement(Tractor, CultivatorImplement, Hitch)),
            (0, new AddJob(Tractor, Cultivated)),
            (0, new AddJob(Tractor, Young)),
            (0, new AddAttachImplement(Tractor2, Trailer1, Hitch)),
            (0, new AddLeaveImplement(Tractor2, Trailer1, Ripe, x, y)),
            (0, new AddAttachImplement(Drill, DrillImplement, Rear)),
            (0, new AddLeaveImplement(Drill, DrillImplement, Ripe, x, y + 40)),
            (10 * MinuteMs, new AddDriveToSpot(Combine, Ripe, x, y - 40) { At = QueuePlace.Now }),
            (12 * MinuteMs + 345, new AddAttachImplement(Tractor, Harrow, Rear) { At = QueuePlace.Now }),
            (12 * MinuteMs + 345, new AddAttachImplement(Tractor, Trailer2, Hitch) { At = QueuePlace.AfterDirect }),
            (50 * MinuteMs, new AddAttachImplement(Tractor2, Trailer1, Hitch) { At = QueuePlace.Now }),
            (50 * MinuteMs, new AddEmptyAtFarmyard(Tractor2) { At = QueuePlace.AfterDirect }),
            (90 * MinuteMs, new ContinuePlan(Tractor)),
            (100 * MinuteMs + 77, new AddDetachInPlace(Tractor, Harrow) { At = QueuePlace.Now }),
        ];
        foreach (var (atMs, command) in game.Append((endMs, null!)))
        {
            while (farm.NowMs < Math.Min(atMs, endMs)) farm.AdvanceTo(Math.Min(Math.Min(atMs, endMs), farm.NowMs + step()));
            if (atMs < endMs) GrainTests.Do(farm, command);
        }
        return farm;
    }

    [Fact]
    public void Speed_doesnt_change_the_result()
    {
        foreach (var end in new[] { 11 * MinuteMs, 53 * MinuteMs, 102 * MinuteMs, 6 * HourMs })
        {
            var once = Play(end, () => end);
            AssertNothingIsLost(once);
            var random = new Random(7);
            foreach (var step in new Func<long>[] { () => 1000, () => 1_440_000, () => random.NextInt64(1, HourMs) })
                Assert.Equal(once.StateHash(), Play(end, step).StateHash());
        }
    }

    [Fact]
    public void A_copy_goes_on_the_same_way_at_any_time()
    {
        var seen = new HashSet<string>();
        for (var atMs = MinuteMs; atMs < 3 * HourMs; atMs += 101_010)
        {
            var farm = Play(atMs, () => atMs);
            foreach (var vehicle in farm.Vehicles) seen.Add($"{vehicle.Activity.GetType().Name} {(vehicle.Activity as Standing)?.Reason} {vehicle.StandsAt is not null}");
            var copy = farm.Copy();
            Assert.Equal(farm.StateHash(), copy.StateHash());
            copy.AdvanceTo(8 * HourMs);
            farm.AdvanceTo(8 * HourMs);
            Assert.Equal(farm.StateHash(), copy.StateHash());
        }
        // The times would be useless if they missed what they are for.
        Assert.Contains("ChangingImplement  True", seen);
        Assert.Contains("Standing ImplementsChanged False", seen);
    }
}
