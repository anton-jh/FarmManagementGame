using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

/// <summary>How a vehicle does its steps of field work: one claimed strip after another, with the stops in between.</summary>
internal sealed class FieldWorker(Vehicle vehicle, FarmSimulation farm)
{
    /// <summary>How wide it would work a step with what is attached now, or null if nothing would work.</summary>
    public double? WorkingWidthMetres(WorkField work) => WorkingFor(work) is { Count: > 0 } implements ? implements.Min(i => i.WorkingWidthMetres) : null;

    /// <summary>The step is first in the queue: goes to the field if there is something to do.</summary>
    public void Begin(WorkField work, long nowMs)
    {
        if (HasWork(work) && WorkingFor(work).Count > 0 && !vehicle.IsOn(work.Field)) vehicle.DriveToEntrance(work, work.Field, nowMs);
        else Arrive(work, nowMs);
    }

    /// <summary>It is at the field: claims a first strip if it can, otherwise waits for one.</summary>
    public void Arrive(WorkField work, long nowMs)
    {
        if (!HasWork(work)) vehicle.FinishStep(nowMs);
        else if (WorkingFor(work).Count == 0) vehicle.StandOffField(work, WaitReason.NoImplement, nowMs);
        else if (!TryStart(work, out var reason, nowMs)) vehicle.StandOffField(work, reason, nowMs);
    }

    /// <summary>It has reached its first strip.</summary>
    public void StartStrip(WorkField work, FieldPass pass, long nowMs) => vehicle.Begin(new Working(nowMs, work, pass), pass.StopMs);

    /// <summary>It has come to where it stops on its strip, or may find that what it waits for there is over.</summary>
    public void GoOn(WorkField work, FieldPass pass, long nowMs)
    {
        var field = pass.Job.Field;
        field.BringUpToDate(nowMs);
        if (!pass.IsStripFinished)
        {
            // Woken by others on the field: its tank is still full.
            if (vehicle.Activity is Standing) return;
            vehicle.Stop(nowMs);
            vehicle.Stand(work, WaitReason.TankFull, nowMs, pass);
            farm.Raise(AlertKind.TankFull, vehicle, work.Field);
            return;
        }
        switch (field.GoOn(pass, nowMs))
        {
            // Turns to its next strip.
            case NextStrip.Claimed when vehicle.Activity is Working:
                farm.Events.Schedule(pass.StopMs, vehicle);
                break;
            case NextStrip.Claimed:
                vehicle.Begin(new Working(nowMs, work, pass), pass.StopMs);
                break;
            case NextStrip.NotReady:
                vehicle.Stop(nowMs);
                vehicle.Stand(work, WaitReason.OtherWorkFirst, nowMs, pass);
                break;
            default:
                vehicle.Stop(nowMs);
                field.Release(pass, nowMs);
                if (!HasWork(work) && vehicle.Tank is { Grams: > 0 } && vehicle.Steps is not [_, EmptyAtFarmyard, ..]) farm.Raise(AlertKind.LeftWithGrain, vehicle, work.Field);
                Arrive(work, nowMs);
                break;
        }
    }

    /// <summary>The job a step is for, or null if it is done or was removed.</summary>
    private FieldJob? JobOf(WorkField work) => farm.Field(work.Field)!.Job(work.Job);

    /// <summary>Whether the step has ground left for this vehicle. What others have claimed is theirs to finish.</summary>
    private bool HasWork(WorkField work) => JobOf(work) is { HasGroundToClaim: true };

    private List<Implement> WorkingFor(WorkField work) => vehicle.Mounted.Items.Select(i => i.Implement).Where(i => !work.SwitchedOff.Contains(i.Id)).ToList();

    /// <summary>Claims a first strip and sets off for it. False if it has to wait, and what for.</summary>
    private bool TryStart(WorkField work, out WaitReason reason, long nowMs)
    {
        var (field, job, implements) = (farm.Field(work.Field)!, JobOf(work)!, new WorkingImplements(WorkingFor(work)));
        if (field.ClaimFirst(job, implements, vehicle.PoseAt(nowMs), out reason) is not { } strip) return false;
        var route = vehicle.RouteToStrip(work.Field, strip, nowMs);
        vehicle.Drive(work, route, field.Start(job, vehicle, implements, strip, nowMs + route.DurationMs), nowMs);
        return true;
    }
}
