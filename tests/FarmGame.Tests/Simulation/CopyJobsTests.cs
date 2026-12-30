using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using FarmGame.Tests.Saves;
using static FarmGame.Tests.Simulation.FarmSimulationTests;
using static FarmGame.Tests.Simulation.GrainTests;
using static FarmGame.Tests.Simulation.TrailerTests;

namespace FarmGame.Tests.Simulation;

/// <summary>Copying the jobs of a field to another one (07, Copying jobs).</summary>
public sealed class CopyJobsTests
{
    private static readonly FieldId From = new(1), To = new(2);

    /// <summary>All fields are stubble. Tractors 1 and 2 have cultivators and tractor 3 has a drill by the time they work.</summary>
    private static FarmSimulation Farm()
    {
        var farm = new FarmSimulation(Map(), Config with { StartCovers = ValueList.Of(GroundCover.Stubble) });
        Do(farm, new AddAttachImplement(Cultivator, CultivatorImplement, Hitch));
        Do(farm, new AddAttachImplement(Cultivator2, Cultivator2Implement, Hitch));
        Do(farm, new AddAttachImplement(Drill, DrillImplement, Rear));
        return farm;
    }

    /// <summary>Two cultivators share a job, a drill follows them, and tractor 1 waits for the drill.</summary>
    private static FarmSimulation Busy()
    {
        var farm = Farm();
        Do(farm, new AddJob(Cultivator, From));
        var tillage = farm.Field(From)!.Jobs[0].Id;
        Do(farm, new JoinJob(Cultivator2, From, tillage));
        Do(farm, new AddJob(Drill, From, JobStart.Following));
        Do(farm, new AddWaitForJob(Cultivator, From, farm.Field(From)!.Jobs[1].Id));
        return farm;
    }

    private static Vehicle Of(FarmSimulation farm, VehicleId id) => farm.Vehicles[id.Value - 1];

    private static JobCopy Plan(FarmSimulation farm) => new(farm, farm.Field(From)!, farm.Field(To)!);

    private static void FinishAll(FarmSimulation farm) => AdvanceUntil(farm, () => farm.Vehicles.All(v => v.Steps.Count == 0));

    [Fact]
    public void Jobs_keep_their_order_vehicles_and_waits()
    {
        var farm = Busy();
        Do(farm, new CopyJobs(From, To));
        var jobs = farm.Field(To)!.Jobs;
        Assert.Equal([JobStart.AfterEarlier, JobStart.Following], jobs.Select(j => j.Start));
        Assert.Equal(2, farm.Field(From)!.Jobs.Count);
        Assert.Equal(jobs[0].Id, Assert.IsType<WorkField>(Of(farm, Cultivator).Steps[^2]).Job);
        Assert.Equal(jobs[1].Id, Assert.IsType<WaitForJob>(Of(farm, Cultivator).Steps[^1]).Job);
        Assert.Equal(jobs[0].Id, Assert.IsType<WorkField>(Of(farm, Cultivator2).Steps[^1]).Job);
        Assert.Equal(jobs[1].Id, Assert.IsType<WorkField>(Of(farm, Drill).Steps[^1]).Job);
        Assert.Empty(Plan(farm).Differences);
        FinishAll(farm);
        Assert.All(farm.Fields, f => Assert.Empty(f.Jobs));
        foreach (var field in new[] { From, To })
        {
            var counts = new int[Enum.GetValues<GroundCover>().Length];
            farm.Ground.CountCovers(farm.Field(field)!.Pixels.Pixels, counts);
            Assert.Equal(farm.Field(field)!.Pixels.Pixels.PixelCount, counts[(int)GroundCover.Drilled]);
        }
    }

    [Fact]
    public void A_job_under_way_is_copied_as_a_whole_one()
    {
        var farm = Busy();
        AdvanceUntil(farm, () => farm.Field(From)!.Jobs[0].WorkedShareAt(farm.NowMs) > 0.3);
        Do(farm, new CopyJobs(From, To));
        Assert.All(farm.Field(To)!.Jobs, j => Assert.False(j.IsStarted));
        Assert.True(farm.Field(From)!.Jobs[0].IsStarted);
    }

    [Fact]
    public void Switched_off_implements_stay_off_but_planned_ones_dont_hold_work_up()
    {
        var farm = Busy();
        Do(farm, new SwitchImplement(Drill, Of(farm, Drill).Steps[^1].Id, DrillImplement, false));
        Do(farm, new CopyJobs(From, To));
        var copy = Assert.IsType<WorkField>(Of(farm, Drill).Steps[^1]);
        Assert.Equal([DrillImplement], copy.SwitchedOff);
        Assert.Null(copy.PlannedWith);
    }

    [Theory]
    [InlineData(CopyStart.AfterEarlier, JobStart.AfterEarlier)]
    [InlineData(CopyStart.Following, JobStart.Following)]
    public void The_first_job_waits_for_or_follows_what_is_there(CopyStart start, JobStart expected)
    {
        var farm = Busy();
        Do(farm, new AddJob(Cultivator2, To));
        var there = farm.Field(To)!.Jobs[0];
        Do(farm, new CopyJobs(From, To, start));
        var jobs = farm.Field(To)!.Jobs;
        Assert.Same(there, jobs[0]);
        Assert.Equal([expected, JobStart.Following], jobs.Skip(1).Select(j => j.Start));
        FinishAll(farm);
    }

    [Fact]
    public void Replacing_takes_away_what_is_there_even_under_way()
    {
        var farm = Farm();
        Do(farm, new AddJob(Cultivator, To));
        AdvanceUntil(farm, () => farm.Field(To)!.Jobs[0].WorkedShareAt(farm.NowMs) > 0.2);
        var old = farm.Field(To)!.Jobs[0].Id;
        Do(farm, new AddJob(Cultivator2, From));
        Do(farm, new AddWaitForJob(Drill, To, old));
        Do(farm, new CopyJobs(From, To, CopyStart.Replace));
        var job = Assert.Single(farm.Field(To)!.Jobs);
        Assert.NotEqual(old, job.Id);
        Assert.False(job.IsStarted);
        Assert.Empty(farm.Field(To)!.Passes);
        Assert.Empty(Of(farm, Cultivator).Steps);
        Assert.Equal(job.Id, Assert.IsType<WorkField>(Of(farm, Cultivator2).Steps[^1]).Job);
        FinishAll(farm);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Combines_get_their_support_whichever_comes_first(bool isTractorFirst)
    {
        var larger = LargerConfig;
        var farm = new FarmSimulation(Map(), larger with
        {
            StartCovers = ValueList.Of(GroundCover.RipeCrop),
            Start = isTractorFirst ? larger.Start with { Vehicles = [.. larger.Start.Vehicles.Reverse()] } : larger.Start,
        });
        var combine = farm.Vehicles.First(v => v.Tank is not null).Id;
        var tractor = farm.Vehicles.First(v => v.Tank is null).Id;
        Do(farm, new AddJob(combine, From));
        Do(farm, new AddAttachImplement(tractor, Trailer1, Hitch));
        Do(farm, new AddSupportJob(tractor, From, farm.Field(From)!.Jobs[0].Id));
        Do(farm, new CopyJobs(From, To));
        Assert.Empty(Plan(farm).Differences);
        Assert.Equal(farm.Field(To)!.Jobs[0].Id, Assert.IsType<SupportJob>(Of(farm, tractor).Steps[^1]).Job);
        FinishAll(farm);
        Assert.Equal(new[] { From, To }.Sum(f => farm.Field(f)!.Pixels.Pixels.PixelCount) * GramsPerPixel, farm.BinSite.Grain.Grams);
    }

    [Fact]
    public void Other_implements_at_the_end_of_the_queue_are_reported_and_used()
    {
        var farm = Farm();
        Do(farm, new AddJob(Cultivator, From));
        var job = farm.Field(From)!.Jobs[0];
        Do(farm, new AddDetachImplement(Cultivator, CultivatorImplement));
        var none = Assert.Single(Plan(farm).Differences);
        Assert.Equal((Of(farm, Cultivator), job), (none.Vehicle, none.Job));
        Assert.Equal([CultivatorImplement], none.Before);
        Assert.Empty(none.After);
        Do(farm, new AddAttachImplement(Cultivator, FrontCultivator, Front));
        Assert.Equal([FrontCultivator], Assert.Single(Plan(farm).Differences).After);
        Do(farm, new CopyJobs(From, To));
        AdvanceUntil(farm, () => farm.Field(To)!.Passes.Count > 0);
        Assert.Equal([FrontCultivator], farm.Field(To)!.Passes[0].Implements.Ids);
    }

    [Fact]
    public void Support_without_a_trailer_by_then_is_reported()
    {
        var farm = new FarmSimulation(Map(), LargerConfig with { StartCovers = ValueList.Of(GroundCover.RipeCrop) });
        Do(farm, new AddJob(Combine, From));
        Do(farm, new AddAttachImplement(Tractor, Trailer1, Hitch));
        Do(farm, new AddSupportJob(Tractor, From, farm.Field(From)!.Jobs[0].Id));
        Do(farm, new AddDetachImplement(Tractor, Trailer1));
        var difference = Assert.Single(Plan(farm).Differences);
        Assert.Equal([Trailer1], difference.Before);
        Assert.Empty(difference.After);
    }

    [Fact]
    public void Spots_are_left_out_and_reported_and_errands_just_left_out()
    {
        var farm = Busy();
        Do(farm, new AddDriveToSpot(Cultivator2, From, 80, 100));
        Do(farm, new AddDriveToFarmyard(Cultivator2));
        Assert.IsType<DriveToSpot>(Assert.Single(Plan(farm).LeftOut).Step);
        var before = Of(farm, Cultivator2).Steps.Count;
        Do(farm, new CopyJobs(From, To));
        Assert.Equal(before + 1, Of(farm, Cultivator2).Steps.Count);
    }

    [Fact]
    public void A_job_with_nobody_on_it_isnt_copied()
    {
        var farm = Busy();
        AdvanceUntil(farm, () => farm.Field(From)!.Jobs[0].WorkedShareAt(farm.NowMs) > 0.1);
        foreach (var id in new[] { Cultivator, Cultivator2 }) Do(farm, new RemoveStep(id, Of(farm, id).Steps[0].Id));
        Assert.Single(farm.AbandonedJobs());
        Do(farm, new CopyJobs(From, To));
        Assert.Equal(JobStart.AfterEarlier, Assert.Single(farm.Field(To)!.Jobs).Start);
    }

    [Fact]
    public void A_refused_copy_changes_nothing()
    {
        var farm = Busy();
        var hash = farm.StateHash();
        Assert.NotNull(farm.Apply(new CopyJobs(From, From, CopyStart.Replace)));
        Assert.NotNull(farm.Apply(new CopyJobs(To, From, CopyStart.Replace)));
        Assert.NotNull(farm.Apply(new CopyJobs(From, new FieldId(99))));
        Assert.NotNull(farm.Apply(new CopyJobs(new FieldId(99), To)));
        Assert.Equal(hash, farm.StateHash());
    }

    [Fact]
    public void Speed_replays_copies_and_saves_dont_change_the_result()
    {
        const long copyMs = 2_000_000, end = 12 * HourMs;
        var once = Play(() => end);
        Assert.Equal(once.StateHash(), Play(() => 60_000).StateHash());
        Assert.Equal(once.StateHash(), Play(() => 1_440_000).StateHash());

        var replayed = new FarmSimulation(Map(), Config with { StartCovers = ValueList.Of(GroundCover.Stubble) });
        foreach (var (atMs, command) in once.Commands)
        {
            replayed.AdvanceTo(atMs);
            Do(replayed, command);
        }
        replayed.AdvanceTo(end);
        Assert.Equal(once.StateHash(), replayed.StateHash());

        var farm = Busy();
        farm.AdvanceTo(copyMs);
        Do(farm, new CopyJobs(From, To));
        var (copy, reloaded) = (farm.Copy(), SaveTestFarms.Reloaded(Map(), farm));
        copy.AdvanceTo(end);
        reloaded.AdvanceTo(end);
        Assert.Equal(once.StateHash(), copy.StateHash());
        Assert.Equal(once.StateHash(), reloaded.StateHash());

        FarmSimulation Play(Func<long> step)
        {
            var played = Busy();
            AdvanceInSteps(copyMs);
            Do(played, new CopyJobs(From, To));
            AdvanceInSteps(end);
            return played;

            void AdvanceInSteps(long toMs)
            {
                while (played.NowMs < toMs) played.AdvanceTo(Math.Min(toMs, played.NowMs + step()));
            }
        }
    }
}
