using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using static FarmGame.Tests.Simulation.FarmSimulationTests;

namespace FarmGame.Tests.Simulation;

/// <summary>Waiting as a step of its own (07, Waiting).</summary>
public sealed class WaitStepTests
{
    private const long HourMs = 3_600_000;

    private static readonly FieldId Cultivated = new(1), Young = new(3), Ripe = new(4);

    private readonly FarmSimulation _farm = new(Map(), Config);

    private Vehicle Vehicle(VehicleId id) => _farm.Vehicles.Single(v => v.Id == id);

    private void Do(Command command) => Assert.Null(_farm.Apply(command));

    private void AdvanceUntil(Func<bool> isSo)
    {
        for (var minute = 0; !isSo(); minute++)
        {
            Assert.True(minute < 60 * 24 * 60, "It never happened.");
            _farm.AdvanceTo(_farm.NowMs + 60_000);
        }
    }

    [Fact]
    public void Waits_until_the_time_and_not_longer_while_later_steps_wait_too()
    {
        Do(new AddWaitUntil(Combine, 5 * HourMs));
        Do(new AddFieldWork(Combine, Ripe));
        _farm.AdvanceTo(5 * HourMs - 1);
        Assert.Equal(WaitReason.NotTimeYet, Assert.IsType<Standing>(Vehicle(Combine).Activity).Reason);
        Assert.Equal(2, Vehicle(Combine).Steps.Count);
        _farm.AdvanceTo(5 * HourMs);
        Assert.IsType<Driving>(Vehicle(Combine).Activity);
        Assert.Single(Vehicle(Combine).Steps);
    }

    [Fact]
    public void A_time_that_has_passed_when_its_turn_comes_is_no_wait()
    {
        Do(new AddFieldWork(Combine, Ripe));
        Do(new AddWaitUntil(Combine, 60_000));
        AdvanceUntil(() => Vehicle(Combine).Steps.Count == 0);
        Assert.Empty(_farm.Field(Ripe)!.Jobs);
    }

    [Fact]
    public void Waits_until_a_job_is_done_and_then_goes_on_at_once()
    {
        Do(new AddFieldWork(Combine, Ripe));
        var job = _farm.Field(Ripe)!.Jobs[0].Id;
        Do(new AddWaitForJob(Combine2, Ripe, job));
        Do(new AddDriveToFarmyard(Combine2));
        while (_farm.Field(Ripe)!.Jobs.Count > 0)
        {
            Assert.Equal(WaitReason.JobNotDone, Assert.IsType<Standing>(Vehicle(Combine2).Activity).Reason);
            _farm.AdvanceTo(_farm.NowMs + 1000);
        }
        Assert.IsType<DriveToFarmyard>(Vehicle(Combine2).Activity.Step);
    }

    [Fact]
    public void Removing_the_job_ends_the_wait()
    {
        Do(new AddFieldWork(Combine, Ripe));
        var job = _farm.Field(Ripe)!.Jobs[0].Id;
        Do(new AddWaitForJob(Combine2, Ripe, job));
        Do(new RemoveJob(Ripe, job));
        Assert.Empty(Vehicle(Combine2).Steps);
    }

    [Fact]
    public void A_job_that_disappears_with_its_last_step_ends_the_wait()
    {
        Do(new AddFieldWork(Combine, Ripe));
        Do(new AddWaitForJob(Combine2, Ripe, _farm.Field(Ripe)!.Jobs[0].Id));
        Do(new RemoveStep(Combine, Vehicle(Combine).Steps[0].Id));
        Assert.Empty(Vehicle(Combine2).Steps);
    }

    [Fact]
    public void Waits_off_the_field()
    {
        Do(new AddFieldWork(Combine, Ripe));
        AdvanceUntil(() => Vehicle(Combine).Activity is Working);
        _farm.AdvanceTo(_farm.NowMs + 200_000);
        Do(new AddWaitUntil(Combine, _farm.NowMs + 10 * HourMs));
        Do(new MoveStep(Combine, Vehicle(Combine).Steps[1].Id, 0));
        AdvanceUntil(() => Vehicle(Combine).Activity is Standing);
        // The test map's road runs along the fields' top edge.
        Assert.Equal(20, Vehicle(Combine).PoseAt(_farm.NowMs).YPx);
        AdvanceUntil(() => Vehicle(Combine).Steps.Count == 0);
        Assert.Empty(_farm.Field(Ripe)!.Jobs);
    }

    [Fact]
    public void Vehicles_waiting_for_each_other_are_seen_in_the_forecast()
    {
        Do(new AddFieldWork(Combine, Ripe));
        Do(new AddFieldWork(Combine2, Young));
        Do(new AddWaitForJob(Combine, Young, _farm.Field(Young)!.Jobs[0].Id));
        Do(new AddWaitForJob(Combine2, Ripe, _farm.Field(Ripe)!.Jobs[0].Id));
        Do(new MoveStep(Combine, Vehicle(Combine).Steps[1].Id, 0));
        Do(new MoveStep(Combine2, Vehicle(Combine2).Steps[1].Id, 0));
        var forecast = Forecast.Run(_farm.Copy());
        foreach (var vehicle in new[] { Combine, Combine2 })
            Assert.True(forecast.Of(vehicle)[^1] is { Kind: ForecastKind.Wait, Reason: WaitReason.JobNotDone, EndMs: null });
    }

    [Fact]
    public void A_time_beyond_the_forecast_isnt_a_wait_without_end()
    {
        var untilMs = _farm.ForecastMs + 5 * HourMs;
        Do(new AddWaitUntil(Combine, untilMs));
        Assert.Equal(untilMs, Assert.Single(Forecast.Run(_farm.Copy()).Of(Combine)).EndMs);
    }

    [Fact]
    public void Waits_that_make_no_sense_are_refused()
    {
        _farm.AdvanceTo(HourMs);
        var before = _farm.StateHash();
        Assert.Equal("That time has passed.", _farm.Apply(new AddWaitUntil(Combine, HourMs)));
        Assert.Equal("The job is already done.", _farm.Apply(new AddWaitForJob(Combine, Cultivated, new JobId(1))));
        Assert.Equal("The job is already done.", _farm.Apply(new AddWaitForJob(Combine, new FieldId(99), new JobId(1))));
        Assert.Equal(before, _farm.StateHash());
    }
}
