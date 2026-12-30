using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>What a vehicle can do about the jobs of a field: work on one, start a new one, support one or wait for it.</summary>
public sealed class JobChoices(FarmSimulation simulation, SpotOrders orders)
{
    /// <summary>A new job on a field that has none, or null if the vehicle can't do that or the field has jobs.</summary>
    public RingOption? First(FarmField field, OrderSpot at) =>
        field.Jobs.Count == 0 && WorkingOf(at).FirstOrDefault() is { } implement && NewJob(field, at, null, JobStart.AfterEarlier) is { Problem: null } option
            ? new RingOption(RingPlace.Right, MenuIcons.For(implement.Kind), option.Text, option)
            : null;

    /// <summary>All that can be done about the jobs there are, or null if there is nothing. What the vehicle can't do for any job is left out.</summary>
    public JobGrid? On(FarmField field, OrderSpot at)
    {
        var rows = new List<JobRow>();
        if (WorkingOf(at).Any())
        {
            rows.Add(RowOf(JobAction.Join, job => About(job, JobRole.Work, at)));
            rows.Add(RowOf(JobAction.Follow, job => NewJob(field, at, job, JobStart.Following)));
            rows.Add(RowOf(JobAction.After, job => NewJob(field, at, job, JobStart.AfterEarlier)));
        }
        rows.Add(RowOf(JobAction.Support, job => About(job, JobRole.Support, at)));
        rows.Add(RowOf(JobAction.WaitFor, job => About(job, JobRole.WaitFor, at)));
        rows.RemoveAll(r => r.Cells.All(c => c.Problem is not null));
        return rows.Count == 0 ? null : new JobGrid(JobGrid.ColumnsOf(field, simulation), rows);

        JobRow RowOf(JobAction action, Func<FieldJob, OrderOption> option) => new(action, field.Jobs.Select(option).ToList());
    }

    /// <summary>The same for another vehicle, or null if it can't do that or has it in its queue already.</summary>
    public OrderOption? Again(GrabbedJob grabbed, OrderSpot at) =>
        grabbed.IsOpen && !grabbed.IsQueuedFor(at.Vehicle) && (grabbed.Role != JobRole.Work || WorkingOf(at).Any()) && About(grabbed.Job, grabbed.Role, at) is { Problem: null } option ? option : null;

    private static IEnumerable<Implement> WorkingOf(OrderSpot at) => at.Mounted.Items.Select(i => i.Implement).Where(i => i.Work is not null);

    private OrderOption About(FieldJob job, JobRole role, OrderSpot at)
    {
        var (vehicle, field) = (at.Vehicle.Id, job.Field.Pixels.Field.Id);
        StepCommand command = role switch
        {
            JobRole.Work => new JoinJob(vehicle, field, job.Id),
            JobRole.Support => new AddSupportJob(vehicle, field, job.Id),
            JobRole.WaitFor => new AddWaitForJob(vehicle, field, job.Id),
            _ => throw new ArgumentOutOfRangeException(nameof(role), role, null),
        };
        return Option(HudText.Name(role, job, simulation), command, at, new JobPreview.About(HudText.JobNumber(job) - 1, role), () => new GrabbedJob(job, role));
    }

    /// <param name="before">The job it goes right behind, or null if the field has none.</param>
    private OrderOption NewJob(FarmField field, OrderSpot at, FieldJob? before, JobStart start)
    {
        var place = before is null ? 0 : HudText.JobNumber(before);
        var text = before is null ? "New job" : start == JobStart.Following ? $"New job, follows job {place}" : $"New job when job {place} is done";
        return Option(text, new AddJob(at.Vehicle.Id, field.Pixels.Field.Id, start, before?.Id), at, new JobPreview.Added(place, [start == JobStart.Following]), () =>
        {
            var work = at.Vehicle.Steps.OfType<WorkField>().Single(w => w.Id == simulation.LastStep);
            return new GrabbedJob(field.Job(work.Job)!, JobRole.Work);
        });
    }

    /// <param name="given">Finds the job right after the command was accepted.</param>
    private OrderOption Option(string text, StepCommand command, OrderSpot at, JobPreview preview, Func<GrabbedJob> given)
    {
        GrabbedJob? job = null;
        return new OrderOption(text, () => job = orders.Give(at, spot => command with { At = spot.Place }) ? given() : null, at.Timing)
        {
            Problem = simulation.ProblemWith(command with { At = at.Place }),
            Preview = preview,
            Job = at is PlanSpot ? () => job : null,
        };
    }
}
