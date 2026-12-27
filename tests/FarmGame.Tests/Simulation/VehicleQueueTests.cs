using FarmGame.Core.Routing;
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
        var home = Vehicle(Drill).PoseAt(0);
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
    public void Waits_at_the_entrance_until_the_field_is_ready_and_starts_by_itself()
    {
        Do(new AddFieldWork(Cultivator, Ripe));
        Do(new AddFieldWork(Combine, Ripe));
        AdvanceUntil(() => Vehicle(Cultivator).Activity is Standing);
        Assert.Equal(Ripe, Assert.IsType<Standing>(Vehicle(Cultivator).Activity).WaitsFor);
        Assert.True(IsOnRoad(Cultivator));
        AdvanceUntil(() => Vehicle(Cultivator).Activity is Working);
        Assert.Equal(0, Count(Ripe, GroundCover.RipeCrop));
        AdvanceUntil(() => IsAll(Ripe, GroundCover.Cultivated));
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
        Do(new AddFieldWork(Combine2, Ripe));
        AdvanceUntil(() =>
        {
            Assert.False(Vehicle(Combine).Activity is Working && Vehicle(Combine2).Activity is Working);
            return Vehicle(Combine).Steps.Count == 0;
        });
        // Nothing is left for the second one, so it goes on waiting.
        Assert.Equal(Ripe, (Vehicle(Combine2).Activity as Standing)?.WaitsFor);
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
        Assert.Null(_farm.Field(Ripe)!.Job);

        // What is left is all the second one works.
        Do(new AddFieldWork(Combine2, Ripe));
        Assert.Equal(left, _farm.Field(Ripe)!.Job!.Plan.AllCells.Length);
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
            Assert.Equal(share, _farm.Field(Ripe)!.Job!.WorkedShareAt(_farm.NowMs), 12);
            if (i != 10) continue;
            Do(new RemoveStep(Combine, Vehicle(Combine).Steps[0].Id));
            Do(new AddFieldWork(Combine, Ripe));
            Assert.Equal(share, _farm.Field(Ripe)!.Job!.WorkedShareAt(_farm.NowMs), 12);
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
        Assert.Equal("There is no vehicle 99.", _farm.Apply(new AddFieldWork(new VehicleId(99), Ripe)));
        Assert.Equal("There is no field 99.", _farm.Apply(new AddFieldWork(Combine, new FieldId(99))));
        Assert.Equal("The vehicle has already done this.", _farm.Apply(new RemoveStep(Combine, new StepId(1))));
        Assert.Equal("The vehicle has already done this.", _farm.Apply(new MoveStep(Combine, new StepId(1), 0)));
        Assert.Equal(before, _farm.StateHash());
        Assert.Empty(_farm.Commands);

        Do(new AddFieldWork(Combine, Ripe));
        Assert.Equal("The queue has no place 1.", _farm.Apply(new MoveStep(Combine, Vehicle(Combine).Steps[0].Id, 1)));
        Assert.Single(_farm.Commands);
    }

    [Fact]
    public void What_happens_is_what_was_forecast()
    {
        Do(new AddFieldWork(Cultivator, Ripe));
        Do(new AddFieldWork(Cultivator2, Ripe));
        Do(new AddFieldWork(Combine, Ripe));
        Do(new AddFieldWork(Combine, Young));
        Do(new AddDriveToFarmyard(Combine));
        Do(new AddFieldWork(Drill, Cultivated));
        Do(new AddFieldWork(Drill, Ripe));
        _farm.AdvanceTo(90_000);
        var forecast = Forecast.Run(_farm.Copy());

        // The second cultivator finds nothing left to do.
        Assert.Contains(forecast.Of(Cultivator2), e => e is { Kind: ForecastKind.Wait, EndMs: null });
        Assert.Contains(forecast.Of(Combine), e => e.Kind == ForecastKind.Wait && e.Field == Young);
        Assert.Equal([ForecastKind.Drive, ForecastKind.Work], forecast.Of(Combine).Take(2).Select(e => e.Kind));

        foreach (var (vehicle, entry) in _farm.Vehicles.SelectMany(v => forecast.Of(v.Id).Select(e => (v, e))).OrderBy(p => p.e.StartMs + 1))
        {
            // Just after it starts, unless that is over already.
            if (entry.StartMs < _farm.NowMs) continue;
            _farm.AdvanceTo(entry.StartMs);
            Assert.Equal(entry.StartMs, vehicle.Activity.StartMs);
            Assert.Equal(entry.Step, vehicle.Activity.Step?.Id);
            Assert.Equal(entry.Kind, vehicle.Activity switch { Driving => ForecastKind.Drive, Working => ForecastKind.Work, _ => ForecastKind.Wait });
        }
    }
}
