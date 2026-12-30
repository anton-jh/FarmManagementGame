using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>What can be done about the jobs of a field.</summary>
public enum JobAction { New, Join, Follow, After, Support, WaitFor }

/// <summary>One kind of thing to do, with an option for each job, or a single one if the field has none.</summary>
public sealed record JobRow(JobAction Action, IReadOnlyList<OrderOption> Cells);

/// <summary>A job as it was when the menu found it.</summary>
/// <param name="Follows">Whether it follows the job before it instead of waiting for it.</param>
/// <param name="WorkedShare">From 0 to 1.</param>
/// <param name="Vehicles">The names of those that have it in their queues.</param>
/// <param name="Kinds">What they do it with.</param>
public sealed record JobColumn(bool Follows, bool IsStarted, double WorkedShare, IReadOnlyList<string> Vehicles, IReadOnlyList<ImplementKind> Kinds);

/// <summary>Options about the jobs of a field: a column for each job, in the field's order, and a row for each thing to do.</summary>
/// <param name="MostAdded">How many new jobs an option adds at most.</param>
public sealed record JobGrid(IReadOnlyList<JobColumn> Columns, IReadOnlyList<JobRow> Rows, int MostAdded = 1)
{
    public static IReadOnlyList<JobColumn> ColumnsOf(FarmField field, FarmSimulation simulation) => field.Jobs.Select((job, i) =>
    {
        var work = (from vehicle in simulation.Vehicles
                    from place in Enumerable.Range(0, vehicle.Steps.Count)
                    where vehicle.Steps[place] is WorkField step && step.Job == job.Id
                    from implement in vehicle.WorkingIn(place)
                    select implement.Kind).Distinct().ToList();
        return new JobColumn(i > 0 && job.Start == JobStart.Following, job.IsStarted, job.WorkedShareAt(simulation.NowMs), HudText.VehiclesOn(job, simulation), work);
    }).ToList();
}
