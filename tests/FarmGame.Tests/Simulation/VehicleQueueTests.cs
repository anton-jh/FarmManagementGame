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
        Do(new AddAttachImplement(Cultivator, CultivatorImplement));
        Do(new AddAttachImplement(Cultivator2, Cultivator2Implement));
        Do(new AddAttachImplement(Drill, DrillImplement));
        AdvanceUntil(() => _farm.Vehicles.All(v => v.Steps.Count == 0));
    }

    private Vehicle Vehicle(VehicleId id) => _farm.Vehicles.Single(v => v.Id == id);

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
        Do(new AddFieldWork(Combine, Ripe, ImplementKind.Harvesting));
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
        Do(new AddFieldWork(Drill, Cultivated, ImplementKind.Seeding));
        Do(new AddDriveToFarmyard(Drill));
        AdvanceUntil(() => Vehicle(Drill).Steps.Count == 1);
        Assert.True(IsAll(Cultivated, GroundCover.Drilled));
        AdvanceUntil(() => Vehicle(Drill).Steps.Count == 0);
        var parked = Vehicle(Drill).PoseAt(_farm.NowMs);
        Assert.Equal((home.XPx, home.YPx), (parked.XPx, parked.YPx));
        Assert.IsType<Standing>(Vehicle(Drill).Activity);
    }

    [Fact]
    public void Waits_at_the_entrance_until_the_field_is_ready_and_starts_by_itself()
    {
        Do(new AddFieldWork(Cultivator, Ripe, ImplementKind.Tillage));
        Do(new AddFieldWork(Combine, Ripe, ImplementKind.Harvesting));
        AdvanceUntil(() => Vehicle(Cultivator).Activity is Standing);
        Assert.Equal(WaitReason.FieldNotReady, Assert.IsType<Standing>(Vehicle(Cultivator).Activity).Reason);
        Assert.True(IsOnRoad(Cultivator));
        AdvanceUntil(() => Vehicle(Cultivator).Activity is Working);
        Assert.Equal(0, Count(Ripe, GroundCover.RipeCrop));
        AdvanceUntil(() => IsAll(Ripe, GroundCover.Cultivated));
    }

    [Fact]
    public void Waits_for_a_crop_to_grow()
    {
        Do(new AddFieldWork(Combine, Young, ImplementKind.Harvesting));
        AdvanceUntil(() => Vehicle(Combine).Activity is Working);
        Assert.InRange(_farm.NowMs, 960 * HourMs, 961 * HourMs);
    }

    [Fact]
    public void One_vehicle_works_a_field_at_a_time()
    {
        Do(new AddFieldWork(Combine, Ripe, ImplementKind.Harvesting));
        Do(new AddFieldWork(Combine2, Ripe, ImplementKind.Harvesting));
        AdvanceUntil(() =>
        {
            Assert.False(Vehicle(Combine).Activity is Working && Vehicle(Combine2).Activity is Working);
            return Vehicle(Combine).Steps.Count == 0;
        });
        // Nothing is left for the second one, so it goes on waiting.
        Assert.Equal(WaitReason.FieldNotReady, (Vehicle(Combine2).Activity as Standing)?.Reason);
    }

    [Fact]
    public void Removed_work_stops_where_it_is_and_another_vehicle_can_finish_it()
    {
        Do(new AddFieldWork(Combine, Ripe, ImplementKind.Harvesting));
        AdvanceUntil(() => Vehicle(Combine).Activity is Working);
        _farm.AdvanceTo(_farm.NowMs + 7 * MinuteMs + 1234);
        var before = Vehicle(Combine).PoseAt(_farm.NowMs);
        var left = Count(Ripe, GroundCover.RipeCrop);
        Do(new RemoveStep(Combine, Vehicle(Combine).Steps[0].Id));
        var after = Vehicle(Combine).PoseAt(_farm.NowMs);
        Assert.Equal((before.XPx, before.YPx), (after.XPx, after.YPx));
        Assert.Equal(left, Count(Ripe, GroundCover.RipeCrop));
        Assert.InRange(left, 1, _farm.Field(Ripe)!.Pixels.Pixels.PixelCount - 1);
        Assert.Null(_farm.Field(Ripe)!.Job);

        // What is left is all the second one works.
        Do(new AddFieldWork(Combine2, Ripe, ImplementKind.Harvesting));
        Assert.Equal(left, _farm.Field(Ripe)!.Job!.Plan.AllCells.Length);
        AdvanceUntil(() => IsAll(Ripe, GroundCover.Stubble));
    }

    [Fact]
    public void The_worked_share_is_the_share_of_the_fields_pixels_even_after_a_break()
    {
        Do(new AddFieldWork(Combine, Ripe, ImplementKind.Harvesting));
        AdvanceUntil(() => Vehicle(Combine).Activity is Working);
        for (var i = 0; i < 20; i++)
        {
            _farm.AdvanceTo(_farm.NowMs + MinuteMs);
            var share = (double)Count(Ripe, GroundCover.Stubble) / _farm.Field(Ripe)!.Pixels.Pixels.PixelCount;
            Assert.Equal(share, _farm.Field(Ripe)!.Job!.WorkedShareAt(_farm.NowMs), 12);
            if (i != 10) continue;
            Do(new RemoveStep(Combine, Vehicle(Combine).Steps[0].Id));
            Do(new AddFieldWork(Combine, Ripe, ImplementKind.Harvesting));
            Assert.Equal(share, _farm.Field(Ripe)!.Job!.WorkedShareAt(_farm.NowMs), 12);
        }
    }

    [Fact]
    public void Moving_another_step_first_breaks_off_the_one_under_way_and_comes_back_to_it()
    {
        Do(new AddFieldWork(Combine, Ripe, ImplementKind.Harvesting));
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
        Do(new AddFieldWork(Combine, Ripe, ImplementKind.Harvesting));
        Do(new AddFieldWork(Combine, Young, ImplementKind.Harvesting));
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
        Assert.Equal("There is no vehicle 99.", _farm.Apply(new AddFieldWork(new VehicleId(99), Ripe, ImplementKind.Harvesting)));
        Assert.Equal("There is no field 99.", _farm.Apply(new AddFieldWork(Combine, new FieldId(99), ImplementKind.Harvesting)));
        Assert.Equal("The vehicle has already done this.", _farm.Apply(new RemoveStep(Combine, new StepId(1))));
        Assert.Equal("The vehicle has already done this.", _farm.Apply(new MoveStep(Combine, new StepId(1), 0)));
        Assert.Equal(before, _farm.StateHash());
        Assert.Equal("There is no implement 'plough'.", _farm.Apply(new AddAttachImplement(Drill, new ImplementId("plough"))));
        Assert.Equal("Combine 1 can't attach implements.", _farm.Apply(new AddAttachImplement(Combine, DrillImplement)));
        Assert.Equal("Combine 1 can't detach its implement.", _farm.Apply(new AddDetachImplement(Combine)));
        Assert.Equal("Combine 1 can't do this kind of work.", _farm.Apply(new AddFieldWork(Combine, Ripe, ImplementKind.Tillage)));
        Assert.Equal(commands, _farm.Commands.Count);

        Do(new AddFieldWork(Combine, Ripe, ImplementKind.Harvesting));
        Assert.Equal("The queue has no place 1.", _farm.Apply(new MoveStep(Combine, Vehicle(Combine).Steps[0].Id, 1)));
        Assert.Equal(commands + 1, _farm.Commands.Count);
    }

    [Fact]
    public void Swapping_in_the_farmyard_puts_the_old_implement_back_in_its_place()
    {
        Do(new AddDetachImplement(Drill));
        Do(new AddAttachImplement(Cultivator, DrillImplement));
        AdvanceUntil(() => _farm.Vehicles.All(v => v.Steps.Count == 0));
        Assert.Equal(DrillImplement, Vehicle(Cultivator).Implement?.Id);
        Assert.Null(Vehicle(Drill).Implement);
        Assert.Null(_farm.HolderOf(CultivatorImplement));
    }

    [Fact]
    public void Waits_in_the_farmyard_for_an_implement_another_vehicle_has_and_never_takes_it()
    {
        Do(new AddAttachImplement(Cultivator, DrillImplement));
        _farm.AdvanceTo(_farm.NowMs + 48 * HourMs);
        Assert.Equal(WaitReason.ImplementInUse, Assert.IsType<Standing>(Vehicle(Cultivator).Activity).Reason);
        Assert.Equal(DrillImplement, Vehicle(Drill).Implement?.Id);
        // It keeps its own until it can swap.
        Assert.Equal(CultivatorImplement, Vehicle(Cultivator).Implement?.Id);

        Do(new AddDetachImplement(Drill));
        AdvanceUntil(() => Vehicle(Cultivator).Implement?.Id == DrillImplement);
    }

    [Fact]
    public void Doesnt_start_work_with_the_wrong_kind_of_implement_and_doesnt_fetch_another()
    {
        Do(new AddDetachImplement(Cultivator));
        Do(new AddFieldWork(Drill, Cultivated, ImplementKind.Tillage));
        _farm.AdvanceTo(_farm.NowMs + 24 * HourMs);
        Assert.Equal(WaitReason.WrongImplement, Assert.IsType<Standing>(Vehicle(Drill).Activity).Reason);
        Assert.Equal(DrillImplement, Vehicle(Drill).Implement?.Id);
        Assert.Null(_farm.Field(Cultivated)!.Job);
        Assert.Contains(Forecast.Run(_farm.Copy()).Of(Drill), e => e is { Reason: WaitReason.WrongImplement, EndMs: null });

        // Putting the right step before it helps.
        Do(new AddFieldWork(Combine, Ripe, ImplementKind.Harvesting));
        AdvanceUntil(() => IsAll(Ripe, GroundCover.Stubble));
        Do(new RemoveStep(Drill, Vehicle(Drill).Steps[0].Id));
        Do(new AddFieldWork(Drill, Ripe, ImplementKind.Tillage));
        Do(new AddAttachImplement(Drill, CultivatorImplement));
        Do(new MoveStep(Drill, Vehicle(Drill).Steps[1].Id, 0));
        AdvanceUntil(() => IsAll(Ripe, GroundCover.Cultivated));
    }

    [Fact]
    public void Either_implement_of_a_kind_will_do()
    {
        Do(new AddFieldWork(Combine, Ripe, ImplementKind.Harvesting));
        Do(new AddFieldWork(Cultivator2, Ripe, ImplementKind.Tillage));
        AdvanceUntil(() => IsAll(Ripe, GroundCover.Cultivated));
    }

    [Fact]
    public void Removing_a_change_on_the_way_there_leaves_the_implements_as_they_were()
    {
        Do(new AddDetachImplement(Drill));
        AdvanceUntil(() => Vehicle(Drill).Implement is null);
        Do(new AddFieldWork(Combine, Ripe, ImplementKind.Harvesting));
        Do(new AddFieldWork(Cultivator, Ripe, ImplementKind.Tillage));
        AdvanceUntil(() => Vehicle(Cultivator).Activity is Standing);
        Do(new AddAttachImplement(Cultivator, DrillImplement));
        Do(new MoveStep(Cultivator, Vehicle(Cultivator).Steps[1].Id, 0));
        _farm.AdvanceTo(_farm.NowMs + 2_000);
        Assert.IsType<Driving>(Vehicle(Cultivator).Activity);
        Do(new RemoveStep(Cultivator, Vehicle(Cultivator).Steps[0].Id));
        Assert.Null(_farm.HolderOf(DrillImplement));
        Assert.Equal(CultivatorImplement, Vehicle(Cultivator).Implement?.Id);
        AdvanceUntil(() => IsAll(Ripe, GroundCover.Cultivated));
    }

    [Fact]
    public void What_happens_is_what_was_forecast()
    {
        Do(new AddFieldWork(Cultivator, Ripe, ImplementKind.Tillage));
        Do(new AddFieldWork(Cultivator2, Ripe, ImplementKind.Tillage));
        Do(new AddFieldWork(Combine, Ripe, ImplementKind.Harvesting));
        Do(new AddFieldWork(Combine, Young, ImplementKind.Harvesting));
        Do(new AddDriveToFarmyard(Combine));
        Do(new AddFieldWork(Drill, Cultivated, ImplementKind.Seeding));
        Do(new AddFieldWork(Drill, Ripe, ImplementKind.Seeding));
        Do(new AddDetachImplement(Drill));
        Do(new AddAttachImplement(Cultivator2, DrillImplement));
        _farm.AdvanceTo(_farm.NowMs + 30_000);
        var forecast = Forecast.Run(_farm.Copy());

        // The second cultivator finds nothing left to do.
        Assert.Contains(forecast.Of(Cultivator2), e => e is { Kind: ForecastKind.Wait, EndMs: null });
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
