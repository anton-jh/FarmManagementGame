using FarmGame.Core.Routing;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using static FarmGame.Tests.Simulation.FarmSimulationTests;

namespace FarmGame.Tests.Simulation;

public sealed class VehicleQueueTests
{
    private const long MinuteMs = 60_000, HourMs = 60 * MinuteMs;

    /// <summary>What the test map's fields start as.</summary>
    private static readonly FieldId Cultivated = new(1), Drilled = new(2), Young = new(3), Ripe = new(4);

    private readonly FarmSimulation _farm = new(Map(), Config);

    /// <summary>Every tractor starts the tests with its implement attached.</summary>
    public VehicleQueueTests()
    {
        Do(new AddAttachImplement(Cultivator, CultivatorImplement, Hitch));
        Do(new AddAttachImplement(Cultivator2, Cultivator2Implement, Hitch));
        Do(new AddAttachImplement(Drill, DrillImplement, Rear));
        AdvanceUntil(() => _farm.Vehicles.All(v => v.Steps.Count == 0));
    }

    private Vehicle Vehicle(VehicleId id) => _farm.Vehicles.Single(v => v.Id == id);

    private JobId JobOn(FieldId field, int place = 0) => _farm.Field(field)!.Jobs[place].Id;

    /// <summary>From front to back.</summary>
    private ImplementId[] Attached(VehicleId id) => Vehicle(id).Mounted.Items.Select(i => i.Implement.Id).ToArray();

    private void Do(Command command) => Assert.Null(_farm.Apply(command));

    private void AdvanceUntil(Func<bool> isSo)
    {
        for (var minute = 0; !isSo(); minute++)
        {
            Assert.True(minute < 60 * 24 * 60, "It never happened.");
            _farm.AdvanceTo(_farm.NowMs + MinuteMs);
        }
    }

    private long Count(FieldId field, GroundCover cover)
    {
        var counts = new int[Enum.GetValues<GroundCover>().Length];
        _farm.Ground.CountCovers(_farm.Field(field)!.Pixels.Pixels, counts);
        return counts[(int)cover];
    }

    private bool IsAll(FieldId field, GroundCover cover) => Count(field, cover) == _farm.Field(field)!.Pixels.Pixels.PixelCount;

    /// <summary>The test map's road runs along the fields' top edge.</summary>
    private bool IsOnRoad(VehicleId id) => Vehicle(id).PoseAt(_farm.NowMs).YPx == 20;

    [Fact]
    public void Drives_to_the_field_works_all_of_it_and_leaves_it()
    {
        Do(new AddFieldWork(Combine, Ripe));
        Assert.IsType<Driving>(Vehicle(Combine).Activity);
        AdvanceUntil(() => Vehicle(Combine).Activity is Working);
        Assert.True(Count(Ripe, GroundCover.RipeCrop) > 0);
        AdvanceUntil(() => Vehicle(Combine).Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Stubble));
        AdvanceUntil(() => Vehicle(Combine).Activity is Standing);
        Assert.True(IsOnRoad(Combine));
    }

    [Fact]
    public void Does_its_steps_in_order_and_goes_home_when_told()
    {
        var home = new FarmSimulation(Map(), Config).Vehicles.Single(v => v.Id == Drill).PoseAt(0);
        Do(new AddFieldWork(Drill, Cultivated));
        Do(new AddDriveToFarmyard(Drill));
        AdvanceUntil(() => Vehicle(Drill).Steps.Count == 1);
        Assert.True(IsAll(Cultivated, GroundCover.Drilled));
        AdvanceUntil(() => Vehicle(Drill).Steps.Count == 0);
        var parked = Vehicle(Drill).PoseAt(_farm.NowMs);
        Assert.Equal((home.XPx, home.YPx), (parked.XPx, parked.YPx));
        Assert.IsType<Standing>(Vehicle(Drill).Activity);
    }

    [Fact]
    public void Waits_at_the_entrance_until_the_job_before_is_done_and_starts_by_itself()
    {
        Do(new AddFieldWork(Combine, Ripe));
        Do(new AddFieldWork(Cultivator, Ripe));
        AdvanceUntil(() => Vehicle(Cultivator).Activity is Standing);
        Assert.Equal(WaitReason.OtherWorkFirst, Assert.IsType<Standing>(Vehicle(Cultivator).Activity).Reason);
        Assert.True(IsOnRoad(Cultivator));
        AdvanceUntil(() => Vehicle(Cultivator).Activity is Working);
        Assert.Equal(0, Count(Ripe, GroundCover.RipeCrop));
        AdvanceUntil(() => IsAll(Ripe, GroundCover.Cultivated));
        Assert.Empty(_farm.Field(Ripe)!.Jobs);
    }

    [Fact]
    public void Waits_for_a_crop_to_grow()
    {
        Do(new AddFieldWork(Combine, Young));
        AdvanceUntil(() => Vehicle(Combine).Activity is Working);
        Assert.InRange(_farm.NowMs, 960 * HourMs, 961 * HourMs);
    }

    [Fact]
    public void One_vehicle_works_a_field_at_a_time()
    {
        Do(new AddFieldWork(Combine, Ripe));
        Do(new AddFieldWork(Combine2, Ripe, JobOn(Ripe)));
        AdvanceUntil(() =>
        {
            Assert.False(Vehicle(Combine).Activity is Working && Vehicle(Combine2).Activity is Working);
            return Vehicle(Combine).Steps.Count == 0;
        });
        // The job is done, so the second one is done with it too.
        Assert.Empty(Vehicle(Combine2).Steps);
    }

    [Fact]
    public void Removed_work_stops_where_it_is_and_another_vehicle_can_finish_it()
    {
        Do(new AddFieldWork(Combine, Ripe));
        AdvanceUntil(() => Vehicle(Combine).Activity is Working);
        _farm.AdvanceTo(_farm.NowMs + 7 * MinuteMs + 1234);
        var before = Vehicle(Combine).PoseAt(_farm.NowMs);
        var left = Count(Ripe, GroundCover.RipeCrop);
        Do(new RemoveStep(Combine, Vehicle(Combine).Steps[0].Id));
        var after = Vehicle(Combine).PoseAt(_farm.NowMs);
        Assert.Equal((before.XPx, before.YPx), (after.XPx, after.YPx));
        Assert.Equal(left, Count(Ripe, GroundCover.RipeCrop));
        Assert.InRange(left, 1, _farm.Field(Ripe)!.Pixels.Pixels.PixelCount - 1);
        Assert.Null(_farm.Field(Ripe)!.Pass);

        // What is left is all the second one works.
        Do(new AddFieldWork(Combine2, Ripe, JobOn(Ripe)));
        Assert.Equal(left, _farm.Field(Ripe)!.Pass!.Plan.AllCells.Length);
        AdvanceUntil(() => IsAll(Ripe, GroundCover.Stubble));
    }

    [Fact]
    public void The_worked_share_is_the_share_of_the_fields_pixels_even_after_a_break()
    {
        Do(new AddFieldWork(Combine, Ripe));
        AdvanceUntil(() => Vehicle(Combine).Activity is Working);
        for (var i = 0; i < 20; i++)
        {
            _farm.AdvanceTo(_farm.NowMs + MinuteMs);
            var share = (double)Count(Ripe, GroundCover.Stubble) / _farm.Field(Ripe)!.Pixels.Pixels.PixelCount;
            Assert.Equal(share, _farm.Field(Ripe)!.Jobs[0].WorkedShareAt(_farm.NowMs), 12);
            if (i != 10) continue;
            Do(new RemoveStep(Combine, Vehicle(Combine).Steps[0].Id));
            Do(new AddFieldWork(Combine, Ripe, JobOn(Ripe)));
            Assert.Equal(share, _farm.Field(Ripe)!.Jobs[0].WorkedShareAt(_farm.NowMs), 12);
        }
    }

    [Fact]
    public void Moving_another_step_first_breaks_off_the_one_under_way_and_comes_back_to_it()
    {
        Do(new AddFieldWork(Combine, Ripe));
        AdvanceUntil(() => Vehicle(Combine).Activity is Working);
        _farm.AdvanceTo(_farm.NowMs + 5 * MinuteMs);
        Do(new AddDriveToFarmyard(Combine));
        Do(new MoveStep(Combine, Vehicle(Combine).Steps[1].Id, 0));
        Assert.IsType<DriveToFarmyard>(Vehicle(Combine).Activity.Step);
        AdvanceUntil(() => Vehicle(Combine).Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Stubble));
    }

    [Fact]
    public void Changes_behind_the_first_step_dont_disturb_it()
    {
        Do(new AddFieldWork(Combine, Ripe));
        Do(new AddFieldWork(Combine, Young));
        Do(new AddDriveToFarmyard(Combine));
        AdvanceUntil(() => Vehicle(Combine).Activity is Working);
        var working = Vehicle(Combine).Activity;
        Do(new MoveStep(Combine, Vehicle(Combine).Steps[2].Id, 1));
        Do(new RemoveStep(Combine, Vehicle(Combine).Steps[2].Id));
        Assert.Same(working, Vehicle(Combine).Activity);
        Assert.Equal(2, Vehicle(Combine).Steps.Count);
    }

    [Fact]
    public void Commands_that_make_no_sense_are_refused_and_change_nothing()
    {
        var before = _farm.StateHash();
        var commands = _farm.Commands.Count;
        Assert.Equal("There is no vehicle 99.", _farm.Apply(new AddFieldWork(new VehicleId(99), Ripe)));
        Assert.Equal("There is no field 99.", _farm.Apply(new AddFieldWork(Combine, new FieldId(99))));
        Assert.Equal("The vehicle has already done this.", _farm.Apply(new RemoveStep(Combine, new StepId(1))));
        Assert.Equal("The vehicle has already done this.", _farm.Apply(new MoveStep(Combine, new StepId(1), 0)));
        Assert.Equal(before, _farm.StateHash());
        Assert.Equal("There is no implement 'plough'.", _farm.Apply(new AddAttachImplement(Drill, new ImplementId("plough"), Rear)));
        Assert.Equal("Combine 1 has nowhere to attach Seed drill.", _farm.Apply(new AddAttachImplement(Combine, DrillImplement, Rear)));
        Assert.Equal("Seed drill doesn't fit there.", _farm.Apply(new AddAttachImplement(Drill, DrillImplement, Hitch)));
        Assert.Equal("Tractor 2 has nowhere to attach Front cultivator.", _farm.Apply(new AddAttachImplement(Cultivator2, FrontCultivator, Front)));
        Assert.Equal("The job is already done.", _farm.Apply(new AddFieldWork(Combine, Ripe, new JobId(1))));
        Assert.Equal("The job is already done.", _farm.Apply(new RemoveJob(Ripe, new JobId(1))));
        Assert.Equal(commands, _farm.Commands.Count);

        Do(new AddFieldWork(Combine, Ripe));
        Assert.Equal("The queue has no place 1.", _farm.Apply(new MoveStep(Combine, Vehicle(Combine).Steps[0].Id, 1)));
        Assert.Equal(commands + 1, _farm.Commands.Count);
    }

    [Fact]
    public void Attaching_where_something_is_puts_that_back_in_its_spot()
    {
        Do(new AddAttachImplement(Drill, Harrow, Rear));
        AdvanceUntil(() => Vehicle(Drill).Steps.Count == 0);
        Assert.Equal([Harrow], Attached(Drill));
        Assert.Null(_farm.HolderOf(DrillImplement));
    }

    [Fact]
    public void Implements_are_ordered_from_front_to_back_and_one_on_another_comes_off_with_it()
    {
        Do(new AddDetachImplement(Drill, DrillImplement));
        AdvanceUntil(() => Attached(Drill).Length == 0);
        Do(new AddDetachImplement(Cultivator, CultivatorImplement));
        Do(new AddAttachImplement(Cultivator, Harrow, Rear));
        Do(new AddAttachImplement(Cultivator, DrillImplement, OnHarrow));
        Do(new AddAttachImplement(Cultivator, FrontCultivator, Front));
        Assert.Equal([FrontCultivator, Harrow, DrillImplement], Vehicle(Cultivator).MountedBefore(4).Items.Select(i => i.Implement.Id));
        AdvanceUntil(() => Vehicle(Cultivator).Steps.Count == 0);
        Assert.Equal([FrontCultivator, Harrow, DrillImplement], Attached(Cultivator));

        Do(new AddDetachImplement(Cultivator, Harrow));
        AdvanceUntil(() => Vehicle(Cultivator).Steps.Count == 0);
        Assert.Equal([FrontCultivator], Attached(Cultivator));
        Assert.Null(_farm.HolderOf(DrillImplement));
    }

    [Fact]
    public void Waits_if_what_an_implement_goes_on_isnt_attached()
    {
        Do(new AddDetachImplement(Drill, DrillImplement));
        Do(new AddAttachImplement(Drill, DrillImplement, OnHarrow));
        AdvanceUntil(() => Vehicle(Drill).Activity is Standing { Reason: not null });
        Assert.Equal(WaitReason.NoMountingPoint, ((Standing)Vehicle(Drill).Activity).Reason);
        Assert.Empty(Attached(Drill));
    }

    [Fact]
    public void A_header_can_be_detached_and_used_by_another_combine()
    {
        Do(new AddDetachImplement(Combine, Header1));
        AdvanceUntil(() => Attached(Combine).Length == 0);
        Do(new AddAttachImplement(Combine2, Header1, Header));
        AdvanceUntil(() => Vehicle(Combine2).Steps.Count == 0);
        Assert.Equal([Header1], Attached(Combine2));
        Assert.Null(_farm.HolderOf(Header2));
    }

    [Fact]
    public void A_harrow_with_a_drill_leaves_what_two_passes_would()
    {
        Do(new AddDetachImplement(Drill, DrillImplement));
        Do(new AddAttachImplement(Drill, Harrow, Rear));
        Do(new AddAttachImplement(Drill, DrillImplement, OnHarrow));
        Do(new AddFieldWork(Combine, Ripe));
        Do(new AddFieldWork(Drill, Ripe));
        AdvanceUntil(() => Vehicle(Drill).Activity is Working);
        // The slower one sets the speed.
        Assert.Equal(8, ((Working)Vehicle(Drill).Activity).Pass.Implements.Settings.SpeedKmPerHour);
        AdvanceUntil(() => Vehicle(Drill).Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Drilled));
    }

    [Fact]
    public void An_implement_switched_off_for_a_step_doesnt_work()
    {
        Do(new AddDetachImplement(Drill, DrillImplement));
        Do(new AddAttachImplement(Drill, Harrow, Rear));
        Do(new AddAttachImplement(Drill, DrillImplement, OnHarrow));
        Do(new AddFieldWork(Combine, Ripe));
        Do(new AddFieldWork(Drill, Ripe));
        Do(new SwitchImplement(Drill, Vehicle(Drill).Steps[^1].Id, DrillImplement, false));
        AdvanceUntil(() => Vehicle(Drill).Steps.Count == 0);
        Assert.True(IsAll(Ripe, GroundCover.Cultivated));
        Assert.Equal([Harrow, DrillImplement], Attached(Drill));
    }

    [Fact]
    public void Switching_an_implement_off_during_work_changes_only_the_rest()
    {
        Do(new AddFieldWork(Combine, Ripe));
        Do(new AddFieldWork(Cultivator, Ripe));
        Do(new AddAttachImplement(Cultivator, FrontCultivator, Front));
        AdvanceUntil(() => Vehicle(Cultivator).Activity is Working);
        _farm.AdvanceTo(_farm.NowMs + 5 * MinuteMs);
        var share = _farm.Field(Ripe)!.Jobs[0].WorkedShareAt(_farm.NowMs);
        Do(new SwitchImplement(Cultivator, Vehicle(Cultivator).Steps[0].Id, CultivatorImplement, false));
        Assert.Equal(share, _farm.Field(Ripe)!.Jobs[0].WorkedShareAt(_farm.NowMs), 12);
        AdvanceUntil(() => Vehicle(Cultivator).Activity is Standing);
        Assert.Equal(WaitReason.NoImplement, ((Standing)Vehicle(Cultivator).Activity).Reason);
    }

    [Fact]
    public void A_job_covers_the_whole_field_even_if_the_ground_already_looks_done()
    {
        Do(new AddFieldWork(Cultivator, Cultivated));
        AdvanceUntil(() => Vehicle(Cultivator).Activity is Working);
        var working = (Working)Vehicle(Cultivator).Activity;
        Assert.Equal(WorkWarning.ChangesNothing, working.Pass.Warning);
        Assert.Equal(_farm.Field(Cultivated)!.Pixels.Pixels.PixelCount, working.Pass.Plan.AllCells.Length);
        AdvanceUntil(() => Vehicle(Cultivator).Steps.Count == 0);
        Assert.Empty(_farm.Field(Cultivated)!.Jobs);
    }

    [Fact]
    public void Works_a_standing_crop_when_told_with_a_warning_in_the_forecast()
    {
        Do(new AddFieldWork(Cultivator, Ripe));
        Assert.Contains(Forecast.Run(_farm.Copy()).Of(Cultivator), e => e.Warning == WorkWarning.DestroysCrop);
        AdvanceUntil(() => IsAll(Ripe, GroundCover.Cultivated));
    }

    [Fact]
    public void Working_a_growing_crop_ends_its_growth()
    {
        Assert.NotNull(_farm.Field(Young)!.GrownMs);
        Do(new AddFieldWork(Cultivator, Young));
        AdvanceUntil(() => Vehicle(Cultivator).Steps.Count == 0);
        Assert.Null(_farm.Field(Young)!.GrownMs);
        _farm.AdvanceTo(_farm.NowMs + 1200 * HourMs);
        Assert.True(IsAll(Young, GroundCover.Cultivated));
    }

    [Fact]
    public void Jobs_on_a_field_are_done_in_order_and_can_be_moved_until_they_start()
    {
        Do(new AddFieldWork(Cultivator, Ripe));
        Do(new AddFieldWork(Combine2, Young));
        Do(new RemoveStep(Cultivator, Vehicle(Cultivator).Steps[0].Id));
        Assert.Empty(_farm.Field(Ripe)!.Jobs);

        // The drill can't work a standing crop, so it holds up the combine until its job is moved back.
        Do(new AddFieldWork(Drill, Ripe));
        Do(new AddFieldWork(Combine, Ripe));
        AdvanceUntil(() => Vehicle(Drill).Activity is Standing && Vehicle(Combine).Activity is Standing);
        Assert.Equal(WaitReason.GroundNotReady, ((Standing)Vehicle(Drill).Activity).Reason);
        Assert.Equal(WaitReason.OtherWorkFirst, ((Standing)Vehicle(Combine).Activity).Reason);
        Do(new MoveJob(Ripe, JobOn(Ripe), 1));
        AdvanceUntil(() => Vehicle(Combine).Activity is Working);
        Assert.Equal("The job has already started.", _farm.Apply(new MoveJob(Ripe, JobOn(Ripe), 1)));
        Assert.Equal("A job that has started comes first.", _farm.Apply(new MoveJob(Ripe, JobOn(Ripe, 1), 0)));
        AdvanceUntil(() => IsAll(Ripe, GroundCover.Drilled));
    }

    [Fact]
    public void Removing_a_job_takes_it_out_of_every_queue_and_stops_the_work()
    {
        Do(new AddFieldWork(Combine, Ripe));
        Do(new AddFieldWork(Combine2, Ripe, JobOn(Ripe)));
        Do(new AddFieldWork(Cultivator, Ripe));
        AdvanceUntil(() => Vehicle(Combine).Activity is Working);
        _farm.AdvanceTo(_farm.NowMs + 5 * MinuteMs);
        Do(new RemoveJob(Ripe, JobOn(Ripe)));
        Assert.Empty(Vehicle(Combine).Steps);
        Assert.Empty(Vehicle(Combine2).Steps);
        Assert.Single(_farm.Field(Ripe)!.Jobs);
        Assert.InRange(Count(Ripe, GroundCover.RipeCrop), 1, _farm.Field(Ripe)!.Pixels.Pixels.PixelCount - 1);
        // The next one works the whole field, crop and stubble alike.
        AdvanceUntil(() => IsAll(Ripe, GroundCover.Cultivated));
    }

    [Fact]
    public void Waits_in_the_farmyard_for_an_implement_another_vehicle_has_and_never_takes_it()
    {
        Do(new AddAttachImplement(Cultivator, DrillImplement, Rear));
        _farm.AdvanceTo(_farm.NowMs + 48 * HourMs);
        Assert.Equal(WaitReason.ImplementInUse, Assert.IsType<Standing>(Vehicle(Cultivator).Activity).Reason);
        Assert.Equal([DrillImplement], Attached(Drill));
        Assert.Equal([CultivatorImplement], Attached(Cultivator));

        Do(new AddDetachImplement(Drill, DrillImplement));
        AdvanceUntil(() => _farm.HolderOf(DrillImplement)?.Id == Cultivator);
    }

    [Fact]
    public void Doesnt_start_work_without_an_implement_and_doesnt_fetch_one()
    {
        Do(new AddDetachImplement(Cultivator, CultivatorImplement));
        Do(new AddFieldWork(Cultivator, Cultivated));
        _farm.AdvanceTo(_farm.NowMs + 24 * HourMs);
        Assert.Equal(WaitReason.NoImplement, Assert.IsType<Standing>(Vehicle(Cultivator).Activity).Reason);
        Assert.Empty(Attached(Cultivator));
        Assert.Contains(Forecast.Run(_farm.Copy()).Of(Cultivator), e => e is { Reason: WaitReason.NoImplement, EndMs: null });

        // Putting the right step before it helps.
        Do(new AddAttachImplement(Cultivator, CultivatorImplement, Hitch));
        Do(new MoveStep(Cultivator, Vehicle(Cultivator).Steps[1].Id, 0));
        AdvanceUntil(() => Vehicle(Cultivator).Steps.Count == 0);
        Assert.Empty(_farm.Field(Cultivated)!.Jobs);
    }

    [Fact]
    public void Removing_a_change_on_the_way_there_leaves_the_implements_as_they_were()
    {
        Do(new AddDetachImplement(Drill, DrillImplement));
        AdvanceUntil(() => Attached(Drill).Length == 0);
        Do(new AddFieldWork(Combine, Ripe));
        Do(new AddFieldWork(Cultivator, Ripe));
        AdvanceUntil(() => Vehicle(Cultivator).Activity is Standing);
        Do(new AddAttachImplement(Cultivator, DrillImplement, Rear));
        Do(new MoveStep(Cultivator, Vehicle(Cultivator).Steps[1].Id, 0));
        _farm.AdvanceTo(_farm.NowMs + 2_000);
        Assert.IsType<Driving>(Vehicle(Cultivator).Activity);
        Do(new RemoveStep(Cultivator, Vehicle(Cultivator).Steps[0].Id));
        Assert.Null(_farm.HolderOf(DrillImplement));
        Assert.Equal([CultivatorImplement], Attached(Cultivator));
        AdvanceUntil(() => IsAll(Ripe, GroundCover.Cultivated));
    }

    [Fact]
    public void What_happens_is_what_was_forecast()
    {
        Do(new AddFieldWork(Combine, Ripe));
        Do(new AddFieldWork(Cultivator, Ripe));
        Do(new AddFieldWork(Cultivator2, Ripe, JobOn(Ripe, 1)));
        Do(new AddFieldWork(Combine, Young));
        Do(new AddDriveToFarmyard(Combine));
        Do(new AddFieldWork(Drill, Cultivated));
        Do(new AddFieldWork(Drill, Ripe));
        Do(new AddDetachImplement(Drill, DrillImplement));
        Do(new AddAttachImplement(Cultivator2, DrillImplement, Rear));
        _farm.AdvanceTo(_farm.NowMs + 30_000);
        var forecast = Forecast.Run(_farm.Copy());

        // The second cultivator waits while the first does the job, then goes on.
        Assert.Contains(forecast.Of(Cultivator2), e => e is { Kind: ForecastKind.Wait, Step: WorkField, EndMs: not null });
        Assert.DoesNotContain(forecast.Of(Cultivator2), e => e.Kind == ForecastKind.Work);
        Assert.Contains(forecast.Of(Combine), e => e.Kind == ForecastKind.Wait && e.Step is WorkField work && work.Field == Young);
        Assert.Equal([ForecastKind.Drive, ForecastKind.Work], forecast.Of(Combine).Take(2).Select(e => e.Kind));

        foreach (var (vehicle, entry) in _farm.Vehicles.SelectMany(v => forecast.Of(v.Id).Select(e => (v, e))).OrderBy(p => p.e.StartMs + 1))
        {
            // Just after it starts, unless that is over already.
            if (entry.StartMs < _farm.NowMs) continue;
            _farm.AdvanceTo(entry.StartMs);
            Assert.Equal(entry.StartMs, vehicle.Activity.StartMs);
            Assert.Equal(entry.Step, vehicle.Activity.Step);
            Assert.Equal(entry.Kind, vehicle.Activity switch { Driving => ForecastKind.Drive, Working => ForecastKind.Work, _ => ForecastKind.Wait });
        }
    }
}
