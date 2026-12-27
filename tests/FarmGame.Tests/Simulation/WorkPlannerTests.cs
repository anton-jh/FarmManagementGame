using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Simulation;
using static FarmGame.Tests.Simulation.FarmSimulationTests;

namespace FarmGame.Tests.Simulation;

public sealed class WorkPlannerTests
{
    private const long DayMs = 86_400_000;

    [Fact]
    public void How_far_ahead_work_is_planned_doesnt_change_the_result()
    {
        var map = Map();
        var hashes = new[] { 0, 1, 60, 400 }.Select(days =>
        {
            var simulation = new FarmSimulation(map, Config with { PlanAheadDays = days });
            while (simulation.NowMs < 70 * DayMs) simulation.AdvanceTo(simulation.NowMs + DayMs / 7);
            return simulation.StateHash();
        });
        Assert.Single(hashes.Distinct());
    }

    [Fact]
    public void A_vehicle_does_one_job_at_a_time_with_its_own_implement()
    {
        var simulation = new FarmSimulation(Map(), Config with { PlanAheadDays = 200 });
        Assert.Contains(simulation.Vehicles, m => m.Jobs.Count > 1);
        foreach (var vehicle in simulation.Vehicles)
        {
            long freeFrom = 0;
            foreach (var job in vehicle.Jobs)
            {
                Assert.Same(vehicle, job.Vehicle);
                Assert.Equal(vehicle.Implement.Leaves, job.Leaves);
                Assert.True(job.StartMs >= freeFrom);
                Assert.True(job.EndMs > job.StartMs);
                freeFrom = job.EndMs;
            }
        }
    }

    [Fact]
    public void A_fields_steps_follow_the_cycle_and_none_starts_before_the_one_before_it_ends()
    {
        var config = Config with { PlanAheadDays = 200 };
        foreach (var field in new FarmSimulation(Map(), config).WorkedFields)
        {
            var steps = field.Steps.ToArray();
            Assert.True(steps.Length > config.Cycle.Count);
            var leaves = config.Cycle.Select(s => s is WorkStep w ? config.Implement(w.Implement).Leaves : ((GrowStep)s).Becomes).ToArray();
            for (var i = 1; i < steps.Length; i++)
            {
                Assert.True(steps[i].StartMs >= steps[i - 1].EndMs);
                Assert.Equal(leaves[(Array.IndexOf(leaves, steps[i - 1].Leaves) + 1) % leaves.Length], steps[i].Leaves);
            }
        }
    }

    [Fact]
    public void Work_goes_to_the_vehicle_that_is_free_first()
    {
        var simulation = new FarmSimulation(Map(), Config with { PlanAheadDays = 200 });
        var jobs = simulation.Vehicles.SelectMany(m => m.Jobs).OrderBy(j => j.Id.Value).ToArray();
        foreach (var job in jobs)
        {
            long FreeFrom(Vehicle vehicle) => jobs.Where(j => j.Vehicle == vehicle && j.Id.Value < job.Id.Value).Select(j => j.EndMs).LastOrDefault();
            var others = simulation.Vehicles.Where(m => m.Implement.Id == job.Vehicle.Implement.Id);
            Assert.All(others, other => Assert.True((FreeFrom(job.Vehicle), job.Vehicle.Id).CompareTo((FreeFrom(other), other.Id)) <= 0));
        }
    }

    [Fact]
    public void A_job_shows_the_share_of_its_pixels_that_is_worked()
    {
        var simulation = new FarmSimulation(Map(), Config);
        var job = simulation.Vehicles[0].Jobs.First();
        var pixels = job.Field.Pixels.Pixels;
        for (var part = 0; part <= 10; part++)
        {
            simulation.AdvanceTo(job.StartMs + (job.EndMs - job.StartMs) * part / 10);
            var worked = 0;
            for (var y = pixels.Top; y < pixels.Bottom; y++)
            for (var x = pixels.Left; x < pixels.Right; x++)
                if (pixels.Contains(x, y) && simulation.Ground[x, y] == GroundCover.Stubble) worked++;
            Assert.Equal((double)worked / pixels.PixelCount, job.WorkedShareAt(simulation.NowMs), 12);
        }
    }

    [Fact]
    public void A_vehicle_waits_where_its_last_job_ended()
    {
        var simulation = new FarmSimulation(Map(), Config);
        var vehicle = simulation.Vehicles[0];
        var job = vehicle.Jobs.First();
        var next = vehicle.Jobs.Skip(1).First();
        Assert.True(next.StartMs > job.EndMs);

        simulation.AdvanceTo((job.EndMs + next.StartMs) / 2);
        Assert.Null(vehicle.JobAt(simulation.NowMs));
        Assert.Equal(job.Plan.PoseAt(job.Plan.DurationMs), vehicle.PoseAt(simulation.NowMs));

        simulation.AdvanceTo(next.StartMs);
        Assert.Same(next, vehicle.JobAt(simulation.NowMs));
    }

    [Fact]
    public void The_calendar_starts_at_midnight_on_the_configs_date() =>
        Assert.Equal(new DateTime(2026, 8, 21, 6, 30, 0), new FarmSimulation(Map(), Config).DateAt(DayMs + 6 * 3_600_000 + 30 * 60_000));
}
