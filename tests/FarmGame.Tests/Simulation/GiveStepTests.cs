using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using static FarmGame.Tests.Simulation.FarmSimulationTests;
using static FarmGame.Tests.Simulation.GrainTests;
using static FarmGame.Tests.Simulation.TrailerTests;

namespace FarmGame.Tests.Simulation;

/// <summary>Moving a step to another vehicle's plan, and what the forecast says of the vehicles (07, Queue and jobs and Forecast).</summary>
public sealed class GiveStepTests
{
    private readonly FarmSimulation _farm = new(Map(), Config);

    private Vehicle Tractor1 => _farm.Vehicles[2];

    private Vehicle Tractor2 => _farm.Vehicles[3];

    private void Do(Command command) => GrainTests.Do(_farm, command);

    [Fact]
    public void A_job_nobody_has_started_moves_with_its_step()
    {
        Do(new AddWaitUntil(Tractor1.Id, 3_600_000));
        Do(new AddJob(Tractor1.Id, Ripe));
        var job = _farm.Field(Ripe)!.Jobs[0].Id;
        Do(new AddDriveToFarmyard(Tractor2.Id));
        Do(new AddWaitUntil(Tractor2.Id, 7_200_000));
        Do(new GiveStep(Tractor1.Id, Tractor1.Steps[1].Id, Tractor2.Id, new QueuePlace.InPlan(0)));
        Assert.IsType<WaitUntil>(Assert.Single(Tractor1.Steps));
        Assert.Equal(job, Assert.IsType<WorkField>(Tractor2.Steps[0]).Job);
        Assert.Equal(job, Assert.Single(_farm.Field(Ripe)!.Jobs).Id);
    }

    [Fact]
    public void Work_under_way_goes_on_with_the_other_vehicle()
    {
        Do(new AddAttachImplement(Tractor1.Id, CultivatorImplement, Hitch));
        Do(new AddJob(Tractor1.Id, Ripe));
        AdvanceUntil(_farm, () => Tractor1.Activity is Working);
        _farm.AdvanceTo(_farm.NowMs + 300_000);
        var job = _farm.Field(Ripe)!.Jobs[0];
        var share = job.WorkedShareAt(_farm.NowMs);
        Do(new GiveStep(Tractor1.Id, Tractor1.Steps[0].Id, Tractor2.Id, QueuePlace.EndOfPlan));
        Assert.Empty(Tractor1.Steps);
        Assert.Equal(job.Id, Assert.IsType<WorkField>(Assert.Single(Tractor2.Steps)).Job);
        Assert.InRange(job.WorkedShareAt(_farm.NowMs), share * 0.9, share);
        Assert.Empty(_farm.AbandonedJobs());
    }

    [Fact]
    public void A_refused_step_stays_where_it_was()
    {
        Do(new AddEmptyAtFarmyard(_farm.Vehicles[0].Id));
        Do(new AddWaitUntil(Tractor1.Id, 3_600_000));
        var hash = _farm.StateHash();
        var wait = Tractor1.Steps[0].Id;
        Assert.NotNull(_farm.Apply(new GiveStep(Tractor1.Id, wait, Tractor1.Id, QueuePlace.EndOfPlan)));
        Assert.NotNull(_farm.Apply(new GiveStep(Tractor1.Id, wait, new VehicleId(99), QueuePlace.EndOfPlan)));
        Assert.NotNull(_farm.Apply(new GiveStep(Tractor1.Id, wait, Tractor2.Id, new QueuePlace.InPlan(5))));
        Assert.NotNull(_farm.Apply(new GiveStep(Tractor2.Id, wait, Tractor1.Id, QueuePlace.EndOfPlan)));
        Assert.Equal(hash, _farm.StateHash());
    }

    [Fact]
    public void A_vehicle_without_a_tank_or_trailer_gets_no_emptying()
    {
        Do(new AddWaitUntil(_farm.Vehicles[0].Id, 3_600_000));
        Do(new AddEmptyAtFarmyard(_farm.Vehicles[0].Id));
        Assert.NotNull(_farm.Apply(new GiveStep(_farm.Vehicles[0].Id, _farm.Vehicles[0].Steps[1].Id, Tractor1.Id, QueuePlace.EndOfPlan)));
        Assert.Equal(2, _farm.Vehicles[0].Steps.Count);
    }

    [Fact]
    public void The_forecast_says_what_a_vehicle_has_and_where_it_is_after_each_entry()
    {
        Do(new AddAttachImplement(Tractor1.Id, CultivatorImplement, Hitch));
        Do(new AddJob(Tractor1.Id, Ripe));
        Do(new AddDetachImplement(Tractor1.Id, CultivatorImplement));
        var entries = Forecast.Run(_farm.Copy()).Of(Tractor1.Id);
        Assert.Contains(entries, e => e.Kind == ForecastKind.Work);
        foreach (var entry in entries)
        {
            _farm.AdvanceTo(entry.EndMs!.Value);
            Assert.Equal(Tractor1.Mounted.Items, entry.After.Mounted.Items);
            var pose = Tractor1.PoseAt(_farm.NowMs);
            Assert.Equal((pose.XPx, pose.YPx), (entry.After.Pose.XPx, entry.After.Pose.YPx));
        }
    }
}
