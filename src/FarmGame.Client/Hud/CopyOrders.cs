using FarmGame.Client.Orders;
using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Copies the jobs of a field to another one. Asks first if jobs would be lost, vehicles will have other implements by then, or something is left out.</summary>
public sealed partial class CopyOrders(FarmSimulation simulation, PlayerOrders orders) : Control
{
    /// <summary>The ways to copy the jobs, or nothing if that can't be done.</summary>
    public IReadOnlyList<HudMenuItem> To(FarmField from, FarmField to)
    {
        if (new JobCopy(simulation, from, to).Problem is not null) return [];
        if (to.Jobs.Count == 0) return [Item("Copy jobs", CopyStart.AfterEarlier)];
        return
        [
            Item($"Copy jobs, follows job {to.Jobs.Count}", CopyStart.Following),
            Item(to.Jobs.Count == 1 ? "Copy jobs when that is done" : "Copy jobs when those are done", CopyStart.AfterEarlier),
            Item("Replace all jobs", CopyStart.Replace),
        ];

        HudMenuItem Item(string text, CopyStart start) => new(text, () => Copy(from, to, start), OrderTiming.Last);
    }

    private void Copy(FarmField from, FarmField to, CopyStart start)
    {
        var copy = new JobCopy(simulation, from, to);
        var notes = new List<DialogList>();
        if (start == CopyStart.Replace) AddNote("Will be lost:", LostOn(to));
        AddNote("Other implements by then:", copy.Differences.Select(Describe));
        AddNote("Can't be copied:", copy.LeftOut.Select(s => $"{s.Vehicle.Name}: {HudText.Name(s.Step, simulation)}"));

        // One that is refused anyway needs no question.
        if (notes.Count == 0 || copy.Problem is not null) Give();
        else if (start == CopyStart.Replace) HudDialog.Ask(this, $"Replace all jobs on {to} with those of {from}?", notes, [new DialogChoice("Replace", default, Give)]);
        else HudDialog.Ask(this, $"Copy the jobs of {from} to {to}?", notes, [new DialogChoice("Copy", default, Give)]);

        void Give() => orders.Give(new CopyJobs(from.Pixels.Field.Id, to.Pixels.Field.Id, start));

        void AddNote(string heading, IEnumerable<string> lines)
        {
            if (lines.ToList() is { Count: > 0 } all) notes.Add(new DialogList(heading, all));
        }
    }

    /// <summary>The jobs on a field, and what vehicles do for them apart from the work.</summary>
    private IEnumerable<string> LostOn(FarmField field)
    {
        foreach (var job in field.Jobs) yield return $"{HudText.JobName(job, simulation)}{(job.IsStarted ? $", {HudText.Percent(job.WorkedShareAt(simulation.NowMs))} done" : "")}";
        foreach (var vehicle in simulation.Vehicles)
        foreach (var step in vehicle.Steps)
            if (((step as SupportJob)?.Job ?? (step as WaitForJob)?.Job) is { } id && field.Job(id) is not null) yield return $"{vehicle.Name}: {HudText.Name(step, simulation)}";
    }

    private string Describe(CopyDifference difference) => $"{difference.Vehicle.Name}, job {HudText.JobNumber(difference.Job)}: {Names(difference.After)} instead of {Names(difference.Before)}";

    private string Names(ValueList<ImplementId> implements) => implements.Count == 0 ? "nothing" : string.Join(" + ", implements.Select(i => simulation.Implement(i)!.Implement.Name));
}
