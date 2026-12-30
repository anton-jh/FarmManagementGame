using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using FarmGame.Tests.Saves;
using static FarmGame.Tests.Simulation.FarmSimulationTests;
using static FarmGame.Tests.Simulation.GrainTests;
using static FarmGame.Tests.Simulation.TrailerTests;

namespace FarmGame.Tests.Simulation;

/// <summary>Orders that replace the queue or come in front of it, and detaching away from the farmyard (07, Queue and jobs and Implements).</summary>
public sealed class QueueOrderTests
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
    public void An_order_in_front_breaks_off_what_is_under_way_which_goes_on_after_it()
    {
        StartPlan();
        var plan = Tractor1.Steps.Select(s => s.Id).ToList();
        Do(SpotOn(Ripe, 550, QueuePlace.Front));
        Assert.IsType<DriveToSpot>(Tractor1.Activity.Step);
        Assert.Equal(plan, Tractor1.Steps.Skip(1).Select(s => s.Id));
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Cultivated));
        Assert.NotNull(Tractor1.ParkedIn);
    }

    [Fact]
    public void An_order_instead_of_the_others_leaves_nothing_else()
    {
        StartPlan();
        Do(SpotOn(Ripe, 550, QueuePlace.Front));
        Do(SpotOn(Ripe, 580, QueuePlace.Instead));
        Assert.Equal(580, Assert.IsType<DriveToSpot>(Assert.Single(Tractor1.Steps)).XPx);
        // The ground that is left stays in the job.
        Assert.Single(_farm.AbandonedJobs());
    }

    [Fact]
    public void Orders_in_front_can_follow_each_other()
    {
        StartPlan();
        Do(SpotOn(Ripe, 550, QueuePlace.Front));
        var first = _farm.LastStep;
        Do(SpotOn(Ripe, 560, new QueuePlace.First(first)));
        var second = _farm.LastStep;
        Do(SpotOn(Ripe, 570, new QueuePlace.First(second)));
        Assert.Equal([550, 560, 570], Tractor1.Steps.Take(3).Cast<DriveToSpot>().Select(s => s.XPx));
        Assert.Equal(5, Tractor1.Steps.Count);

        // Once the one before is done, the next goes to the very front.
        AdvanceUntil(() => Tractor1.Steps.All(s => s.Id != second));
        Do(SpotOn(Ripe, 580, new QueuePlace.First(second)));
        Assert.Equal(580, Assert.IsType<DriveToSpot>(Tractor1.Steps[0]).XPx);
    }

    [Fact]
    public void Steps_go_where_they_are_told_in_the_queue()
    {
        StartPlan();
        Do(SpotOn(Ripe, 560, new QueuePlace.InQueue(1)));
        Do(SpotOn(Ripe, 570, QueuePlace.End));
        Assert.Equal([typeof(WorkField), typeof(DriveToSpot), typeof(DriveToFarmyard), typeof(DriveToSpot)], Tractor1.Steps.Select(s => s.GetType()));
        Assert.Equal("The queue has no place 5.", _farm.Apply(SpotOn(Ripe, 570, new QueuePlace.InQueue(5))));
        Assert.Equal("The queue has no place -1.", _farm.Apply(SpotOn(Ripe, 570, new QueuePlace.InQueue(-1))));
    }

    [Fact]
    public void Clearing_the_queue_leaves_nothing_to_do()
    {
        Assert.Equal("Tractor 1 has nothing to do.", _farm.Apply(new ClearQueue(Cultivator)));
        StartPlan();
        Do(new ClearQueue(Cultivator));
        Assert.Empty(Tractor1.Steps);
        Assert.Single(_farm.AbandonedJobs());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_full_combine_goes_on_with_its_job_after_emptying(bool isJobAlone)
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        var combine = farm.Vehicles[0];
        GrainTests.Do(farm, new AddJob(Combine, Ripe) { At = isJobAlone ? QueuePlace.Instead : QueuePlace.End });
        GrainTests.AdvanceUntil(farm, () => combine.Activity is Standing { Reason: WaitReason.TankFull });
        var cut = CutPixels(farm);
        GrainTests.Do(farm, new AddEmptyAtFarmyard(Combine) { At = QueuePlace.Front });
        GrainTests.AdvanceUntil(farm, () => CutPixels(farm) > cut);
        Assert.NotEqual(0, farm.BinSite.Grain.Grams);
        AssertNothingIsLost(farm);
    }

    [Fact]
    public void Several_steps_are_added_together_or_not_at_all()
    {
        StartPlan();
        var before = _farm.StateHash();
        StepCommand drive = new AddDriveToFarmyard(Cultivator), noTank = new AddEmptyAtFarmyard(Cultivator);
        Assert.Equal("Tractor 1 has no tank or trailer.", _farm.Apply(new AddSteps(Cultivator, [new AddJob(Cultivator, Young), drive, noTank]) { At = QueuePlace.Instead }));
        Assert.Equal("The steps are for different vehicles.", _farm.Apply(new AddSteps(Cultivator, [drive, new AddDriveToFarmyard(Drill)])));
        Assert.Equal("There is nothing to add.", _farm.Apply(new AddSteps(Cultivator, [])));
        Assert.Equal("Tractor 1 has no tank or trailer.", _farm.ProblemWith(new AddEmptyAtFarmyard(Cultivator)));
        Assert.Null(_farm.ProblemWith(new AddJob(Cultivator, Young)));
        Assert.Equal(before, _farm.StateHash());
    }

    [Fact]
    public void Several_steps_stay_together_in_front_though_the_first_is_done_at_once()
    {
        Attach(Cultivator, CultivatorImplement, Hitch);
        Do(new AddWaitUntil(Cultivator, _farm.NowMs + HourMs));
        // It is in the farmyard already.
        Do(new AddSteps(Cultivator, [new AddDriveToFarmyard(Cultivator), new AddDetachImplement(Cultivator, CultivatorImplement)]) { At = QueuePlace.Front });
        Assert.Equal([typeof(DetachImplement), typeof(WaitUntil)], Tractor1.Steps.Select(s => s.GetType()));
    }

    [Fact]
    public void Later_steps_of_an_order_count_on_the_earlier_ones()
    {
        Do(new AddSteps(Cultivator, [new AddAttachImplement(Cultivator, CultivatorImplement, Hitch), new AddLeaveImplement(Cultivator, CultivatorImplement, Ripe, 565, 120)]));
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.Equal(Ripe, _farm.Implement(CultivatorImplement)!.LeftAt!.Field);
    }

    [Fact]
    public void Taking_an_implement_leaves_the_other_vehicle_its_queue_and_its_work_waits()
    {
        StartPlan();
        var plan = Tractor1.Steps.Select(s => s.Id).ToList();
        Do(new AddWaitUntil(Cultivator2, _farm.NowMs + 48 * HourMs));
        Assert.Equal([0], OrderCosts.Taking(Tractor1, CultivatorImplement));
        Do(new TakeImplement(Cultivator2, CultivatorImplement, Hitch) { At = QueuePlace.Instead });
        Assert.IsType<DetachInPlace>(Tractor1.Steps[0]);
        Assert.Equal(plan, Tractor1.Steps.Skip(1).Select(s => s.Id));
        Assert.IsType<AttachImplement>(Assert.Single(_farm.Vehicles[3].Steps));
        AdvanceUntil(() => _farm.HolderOf(CultivatorImplement)?.Id == Cultivator2);
        Assert.Equal(plan, Tractor1.Steps.Select(s => s.Id));
        Assert.Equal(WaitReason.NoImplement, Assert.IsType<Standing>(Tractor1.Activity).Reason);

        // With something else it waits too.
        Do(new AddAttachImplement(Cultivator, Cultivator2Implement, Hitch) { At = QueuePlace.Front });
        AdvanceUntil(() => Tractor1.Activity is Standing { Reason: WaitReason.ImplementsChanged });
    }

    [Fact]
    public void Taking_an_implement_twice_doesnt_start_the_detaching_over()
    {
        StartPlan();
        Do(new TakeImplement(Cultivator2, CultivatorImplement, Hitch) { At = QueuePlace.Instead });
        var detaching = Tractor1.Activity;
        Assert.IsType<ChangingImplement>(detaching);
        _farm.AdvanceTo(_farm.NowMs + MinuteMs);
        Do(new TakeImplement(Cultivator2, CultivatorImplement, Hitch) { At = QueuePlace.Instead });
        Assert.Same(detaching, Tractor1.Activity);
    }

    [Fact]
    public void An_implement_isnt_taken_on_a_road_and_both_queues_stay()
    {
        Attach(Cultivator, CultivatorImplement, Hitch);
        Do(new AddJob(Cultivator, Ripe));
        Do(new AddWaitUntil(Cultivator2, _farm.NowMs + 48 * HourMs));
        _farm.AdvanceTo(_farm.NowMs + 10_000);
        var before = _farm.StateHash();
        Assert.Equal("Tractor 1 is on a road.", _farm.Apply(new TakeImplement(Cultivator2, CultivatorImplement, Hitch) { At = QueuePlace.Instead }));
        Assert.Equal(before, _farm.StateHash());
    }

    [Fact]
    public void Replacing_costs_nothing_worth_asking_about_for_a_single_errand()
    {
        Assert.Empty(OrderCosts.Replacing(Tractor1));
        Do(SpotOn(Ripe, 550, QueuePlace.End));
        Assert.Empty(OrderCosts.Replacing(Tractor1));
        Do(SpotOn(Ripe, 560, QueuePlace.End));
        Assert.Equal([0, 1], OrderCosts.Replacing(Tractor1));
        Do(new AddJob(Cultivator, Ripe) { At = QueuePlace.Instead });
        Assert.Equal([0], OrderCosts.Replacing(Tractor1));
    }

    [Fact]
    public void Taking_costs_only_work_that_uses_the_implement()
    {
        Attach(Cultivator, Harrow, Rear);
        Attach(Cultivator, DrillImplement, OnHarrow);
        Do(new AddJob(Cultivator, Ripe));
        Do(new AddJob(Cultivator, Young));
        Do(new SwitchImplement(Cultivator, Tractor1.Steps[1].Id, DrillImplement, false));
        Do(new AddDetachImplement(Cultivator, Harrow));
        Do(new AddJob(Cultivator, Cultivated));
        Assert.Equal([0], OrderCosts.Taking(Tractor1, DrillImplement));
        Assert.Equal([0, 1], OrderCosts.Taking(Tractor1, Harrow));
        Assert.Empty(OrderCosts.Taking(Tractor1, CultivatorImplement));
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
    public void Detaching_all_leaves_everything_in_the_farmyard_and_keeps_the_rest()
    {
        Attach(Cultivator, Harrow, Rear);
        Attach(Cultivator, DrillImplement, OnHarrow);
        Do(new AddJob(Cultivator, Ripe));
        AdvanceUntil(() => Tractor1.Activity is Working);
        // The drill comes off with the harrow.
        Assert.Equal(Harrow, Assert.IsType<AddDetachImplement>(Assert.Single(CombinedOrders.DetachAll(Tractor1, QueuePlace.Front).Steps)).Implement);
        Do(CombinedOrders.DetachAll(Tractor1, QueuePlace.Front));
        AdvanceUntil(() => Tractor1.Mounted.Items.Count == 0);
        Assert.NotNull(Tractor1.ParkedIn);
        Assert.IsType<WorkField>(Assert.Single(Tractor1.Steps));
    }

    [Fact]
    public void Detaching_all_after_other_steps_counts_what_they_change()
    {
        Attach(Cultivator, Harrow, Rear);
        Do(new AddAttachImplement(Cultivator, FrontCultivator, new MountPlace(MountPoint.FrontThreePoint)) { At = QueuePlace.Front });
        Do(CombinedOrders.DetachAll(Tractor1, QueuePlace.End));
        Assert.Equal([FrontCultivator, Harrow], Tractor1.Steps.OfType<DetachImplement>().Select(s => s.Implement));
        Assert.Equal(3, Tractor1.Steps.Count);
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.Empty(Tractor1.Mounted.Items);
    }

    [Fact]
    public void Detaching_all_in_the_queue_goes_where_it_was_added()
    {
        Attach(Cultivator, Harrow, Rear);
        Do(new AddAttachImplement(Cultivator, FrontCultivator, new MountPlace(MountPoint.FrontThreePoint)));
        Do(new AddDriveToFarmyard(Cultivator));
        Do(CombinedOrders.DetachAll(Tractor1, new QueuePlace.InQueue(1)));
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
        Do(SpotOn(Ripe, 550, QueuePlace.Front));
        Do(CombinedOrders.FreeUp(Tractor1));
        Assert.DoesNotContain(Tractor1.Steps, s => s is WorkField);
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        AssertFree(Tractor1);
        // It is free already, so there is nothing to do.
        Do(CombinedOrders.FreeUp(Tractor1));
        AssertFree(Tractor1);
    }

    [Fact]
    public void Freeing_up_a_parked_tractor_works()
    {
        Attach(Cultivator, CultivatorImplement, Hitch);
        Do(new AddWaitUntil(Cultivator, _farm.NowMs + HourMs) { At = QueuePlace.Front });
        Do(new AddDriveToFarmyard(Cultivator));
        Do(CombinedOrders.FreeUp(Tractor1));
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
        Do(CombinedOrders.FreeUp(combine));
        AdvanceUntil(() => combine.Steps.Count == 0);
        AssertFree(combine);
        Assert.NotEqual(0, _farm.BinSite.Grain.Grams);
        AssertNothingIsLost(_farm);
    }

    [Fact]
    public void Planned_work_doesnt_start_with_other_implements_until_the_player_says_so()
    {
        StartPlan();
        Do(new AddAttachImplement(Cultivator, Cultivator2Implement, Hitch) { At = QueuePlace.Front });
        Assert.Contains(Forecast.Run(_farm.Copy()).Of(Cultivator), e => e is { Reason: WaitReason.ImplementsChanged, EndMs: null });
        AdvanceUntil(() => Tractor1.Activity is Standing { Reason: WaitReason.ImplementsChanged });
        _farm.AdvanceTo(_farm.NowMs + HourMs);
        Assert.False(IsAll(Ripe, GroundCover.Cultivated));

        Do(new ContinueWork(Cultivator));
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Cultivated));
        Assert.Equal("Tractor 1 already goes on with its work.", _farm.Apply(new ContinueWork(Cultivator)));
    }

    [Fact]
    public void Planned_work_goes_on_by_itself_once_the_implements_are_back()
    {
        StartPlan();
        Do(new AddAttachImplement(Cultivator, Cultivator2Implement, Hitch) { At = QueuePlace.Front });
        AdvanceUntil(() => Tractor1.Activity is Standing { Reason: WaitReason.ImplementsChanged });
        Do(new AddAttachImplement(Cultivator, CultivatorImplement, Hitch) { At = QueuePlace.Front });
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Cultivated));
    }

    [Fact]
    public void Only_implements_that_would_work_matter()
    {
        StartPlan();
        Do(new AddAttachImplement(Cultivator, FrontCultivator, Front) { At = QueuePlace.Front });
        AdvanceUntil(() => Tractor1.Activity is Standing { Reason: WaitReason.ImplementsChanged });
        Do(new SwitchImplement(Cultivator, Tractor1.Steps[0].Id, FrontCultivator, false));
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Cultivated));
    }

    [Fact]
    public void Work_queued_with_a_change_of_implements_starts()
    {
        StartPlan();
        Do(new AddAttachImplement(Cultivator, Cultivator2Implement, Hitch) { At = QueuePlace.Front });
        // Both the work added later and the work behind a change the player put there are meant as they are now.
        Do(new AddJob(Cultivator, Young));
        Do(new AddAttachImplement(Cultivator, FrontCultivator, Front) { At = new QueuePlace.InQueue(0) });
        Assert.All(Tractor1.Steps.OfType<WorkField>(), w => Assert.Null(w.PlannedWith));
        AdvanceUntil(() => Tractor1.Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Cultivated));
    }

    [Fact]
    public void Continuing_doesnt_disturb_work_under_way()
    {
        StartPlan();
        Do(new AddJob(Cultivator, Young));
        // Work there would still be with what it was planned with, because the front cultivator comes off again.
        Do(new AddSteps(Cultivator, [new AddAttachImplement(Cultivator, FrontCultivator, Front), new AddDetachImplement(Cultivator, FrontCultivator)]) { At = QueuePlace.Front });
        AdvanceUntil(() => Tractor1.Activity is Working);
        var working = Tractor1.Activity;
        Do(new ContinueWork(Cultivator));
        Assert.Same(working, Tractor1.Activity);
    }

    [Fact]
    public void An_implement_detached_during_work_stays_there_and_can_be_fetched()
    {
        StartPlan();
        Assert.IsType<Working>(Tractor1.Activity);
        var pose = Tractor1.PoseAt(_farm.NowMs);
        Do(new AddDetachInPlace(Cultivator, CultivatorImplement) { At = QueuePlace.Front });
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
    public void An_order_instead_of_detaching_leaves_the_implement_on()
    {
        StartPlan();
        Do(new AddDetachInPlace(Cultivator, CultivatorImplement) { At = QueuePlace.Front });
        _farm.AdvanceTo(_farm.NowMs + MinuteMs);
        Do(SpotOn(Ripe, 550, QueuePlace.Instead));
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
        Do(new AddDetachInPlace(Cultivator, CultivatorImplement) { At = QueuePlace.Front });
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
        Assert.Equal("Tractor 1 is on a road.", _farm.Apply(new AddDetachInPlace(Cultivator, CultivatorImplement) { At = QueuePlace.Front }));
        Assert.Equal("Tractor 1 won't have Seed drill 1 then.", _farm.Apply(new AddDetachInPlace(Cultivator, DrillImplement) { At = QueuePlace.Front }));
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

    /// <summary>Two combines and three tractors whose queues are interrupted in every way there is.</summary>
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
            (10 * MinuteMs, new AddDriveToSpot(Combine, Ripe, x, y - 40) { At = QueuePlace.Front }),
            (12 * MinuteMs + 345, new AddAttachImplement(Tractor, Harrow, Rear) { At = QueuePlace.Front }),
            (12 * MinuteMs + 345, new AddAttachImplement(Tractor, Trailer2, Hitch) { At = QueuePlace.End }),
            (50 * MinuteMs, new AddAttachImplement(Tractor2, Trailer1, Hitch) { At = QueuePlace.Front }),
            (50 * MinuteMs, new AddEmptyAtFarmyard(Tractor2) { At = QueuePlace.End }),
            (90 * MinuteMs, new ContinueWork(Tractor)),
            (100 * MinuteMs + 77, new AddDetachInPlace(Tractor, Harrow) { At = QueuePlace.Front }),
            (101 * MinuteMs, new TakeImplement(Drill, Trailer2, Hitch) { At = QueuePlace.Instead }),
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
    public void A_copy_and_a_reloaded_save_go_on_the_same_way_at_any_time()
    {
        var seen = new HashSet<string>();
        for (var atMs = MinuteMs; atMs < 3 * HourMs; atMs += 101_010)
        {
            var farm = Play(atMs, () => atMs);
            foreach (var vehicle in farm.Vehicles) seen.Add($"{vehicle.Activity.GetType().Name} {(vehicle.Activity as Standing)?.Reason} {vehicle.StandsAt is not null}");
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
        Assert.Contains("ChangingImplement  True", seen);
        Assert.Contains("Standing ImplementsChanged False", seen);
    }
}
