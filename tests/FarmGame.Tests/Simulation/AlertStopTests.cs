using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using static FarmGame.Tests.Simulation.FarmSimulationTests;
using static FarmGame.Tests.Simulation.GrainTests;

namespace FarmGame.Tests.Simulation;

/// <summary>Stopping for what the player has to react to (03, Interrupting events and Skipping).</summary>
public sealed class AlertStopTests
{
    private const long EndMs = 30 * HourMs;

    /// <summary>A combine that fills its tank, beside a tractor that goes on working.</summary>
    private static FarmSimulation Harvest()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        Do(farm, new AddJob(Combine, Ripe));
        Do(farm, new AddAttachImplement(Cultivator, CultivatorImplement, Hitch));
        Do(farm, new AddJob(Cultivator, new FieldId(1)));
        return farm;
    }

    [Fact]
    public void An_advance_stops_at_the_moment_of_an_alert_as_if_it_had_been_asked_to_end_there()
    {
        var farm = Harvest();
        Assert.True(farm.AdvanceToAlert(EndMs));
        Assert.Equal((AlertKind.TankFull, farm.NowMs), (Assert.Single(farm.Alerts).Kind, farm.Alerts[0].AtMs));
        Assert.InRange(farm.NowMs, 1, EndMs - 1);

        var other = Harvest();
        other.AdvanceTo(farm.NowMs);
        Assert.Equal(other.StateHash(), farm.StateHash());
    }

    [Theory]
    [InlineData(EndMs)]
    [InlineData(1_440_000)]
    [InlineData(7_919)]
    public void Stopping_and_going_on_gives_the_same_result_as_never_stopping(long stepMs)
    {
        var whole = Harvest();
        whole.AdvanceTo(EndMs);

        var farm = Harvest();
        var stops = 0;
        while (farm.NowMs < EndMs)
            if (farm.AdvanceToAlert(Math.Min(EndMs, farm.NowMs + stepMs))) stops++;
        Assert.Equal(farm.Alerts.Select(a => a.AtMs).Distinct().Count(), stops);
        Assert.Equal(whole.StateHash(), farm.StateHash());
    }

    [Fact]
    public void A_command_given_at_a_stop_has_the_same_effect_when_it_is_replayed()
    {
        var farm = Harvest();
        Assert.True(farm.AdvanceToAlert(EndMs));
        Do(farm, new AddEmptyAtFarmyard(Combine) { At = QueuePlace.Front });
        farm.AdvanceTo(EndMs);

        var replayed = new FarmSimulation(Map(), LargerConfig);
        foreach (var (atMs, command) in farm.Commands)
        {
            replayed.AdvanceTo(atMs);
            Do(replayed, command);
        }
        replayed.AdvanceTo(EndMs);
        Assert.Equal(farm.StateHash(), replayed.StateHash());
    }

    [Fact]
    public void Without_an_alert_it_gets_to_the_end()
    {
        var farm = new FarmSimulation(Map(), Config);
        Assert.False(farm.AdvanceToAlert(EndMs));
        Assert.Equal(EndMs, farm.NowMs);
    }

    [Fact]
    public void A_wait_that_only_the_player_can_end_is_one_alert()
    {
        var farm = new FarmSimulation(Map(), Config);
        Do(farm, new AddWaitUntil(Cultivator, HourMs));
        Do(farm, new AddJob(Cultivator, new FieldId(1)));
        Assert.Empty(farm.Alerts);

        Assert.True(farm.AdvanceToAlert(EndMs));
        var alert = Assert.Single(farm.Alerts);
        Assert.Equal((AlertKind.NeedsPlayer, Cultivator, WaitReason.NoImplement), (alert.Kind, alert.Vehicle, alert.Wait!.Reason));
        Assert.Equal(farm.NowMs, alert.AtMs);

        Assert.False(farm.AdvanceToAlert(EndMs));
        Assert.Single(farm.Alerts);
    }

    [Fact]
    public void Implements_that_cant_be_attached_are_an_alert()
    {
        var farm = new FarmSimulation(Map(), Config);
        Do(farm, new AddAttachImplement(Drill, Harrow, Rear));
        Do(farm, new AddAttachImplement(Drill, DrillImplement, OnHarrow));
        Do(farm, new AddDetachImplement(Drill, DrillImplement));
        Do(farm, new AddDetachImplement(Drill, Harrow));
        Do(farm, new AddAttachImplement(Drill, DrillImplement, OnHarrow));
        Assert.True(farm.AdvanceToAlert(EndMs));
        Assert.Equal(WaitReason.NoMountingPoint, Assert.Single(farm.Alerts).Wait!.Reason);
    }

    [Fact]
    public void The_forecast_says_where_waits_without_an_end_begin()
    {
        var farm = new FarmSimulation(Map(), LargerConfig);
        // The second combine waits for a job that stops for good when the first one's tank is full.
        Do(farm, new AddJob(Combine, Ripe));
        Do(farm, new AddWaitUntil(Combine2, 2 * HourMs));
        Do(farm, new AddWaitForJob(Combine2, Ripe, new JobId(1)));
        var forecast = Forecast.Run(farm.Copy());

        var stops = new List<(long AtMs, VehicleId Vehicle)>();
        for (var waits = forecast.NextEndlessWaits(0); waits.Count > 0; waits = forecast.NextEndlessWaits(waits[0].Wait.StartMs))
        {
            Assert.Single(waits.Select(w => w.Wait.StartMs).Distinct());
            stops.AddRange(waits.Select(w => (w.Wait.StartMs, w.Vehicle)));
        }
        Assert.Equal([Combine, Combine2], stops.Select(s => s.Vehicle).Order());
        foreach (var (atMs, vehicle) in stops)
        {
            farm.AdvanceTo(atMs);
            Assert.Equal(atMs, Assert.IsType<Standing>(farm.Vehicles[vehicle.Value - 1].Activity).StartMs);
        }
    }
}
