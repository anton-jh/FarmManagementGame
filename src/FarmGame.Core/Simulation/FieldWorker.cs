using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

/// <summary>How a vehicle does its steps of field work: one claimed strip after another, with the stops in between.</summary>
internal sealed class FieldWorker(Vehicle vehicle, FarmSimulation farm)
{
    /// <summary>How wide it would work a step with what is attached now, or null if nothing would work.</summary>
    public double? WorkingWidthMetres(WorkField work) => WorkingFor(work) is { Count: > 0 } implements ? implements.Min(i => i.Work!.WorkingWidthMetres) : null;

    /// <summary>The step is first in the queue: goes to the field if there is something to do.</summary>
    public void Begin(WorkField work, long nowMs)
    {
        if (HasWork(work) && WorkingFor(work).Count > 0 && HasPlannedImplements(work) && !vehicle.IsOn(work.Field)) vehicle.DriveToEntrance(work, work.Field, nowMs);
        else Arrive(work, nowMs);
    }

    /// <summary>It is at the field: claims a first strip if it can, otherwise waits for one.</summary>
    public void Arrive(WorkField work, long nowMs)
    {
        if (!HasWork(work)) Finish(work, nowMs);
        else if (WorkingFor(work).Count == 0) vehicle.StandOffField(work, WaitReason.NoImplement, nowMs);
        else if (!HasPlannedImplements(work)) vehicle.StandOffField(work, WaitReason.ImplementsChanged, nowMs);
        else if (!TryStart(work, out var reason, nowMs)) vehicle.StandOffField(work, reason, nowMs);
    }

    /// <summary>It has reached its first strip.</summary>
    public void StartStrip(WorkField work, FieldPass pass, long nowMs) => vehicle.Begin(new Working(nowMs, work, pass), pass.StopMs);

    /// <summary>It has come to where it stops on its strip, or may find that what it waits for there is over.</summary>
    public void GoOn(WorkField work, FieldPass pass, long nowMs)
    {
        var field = pass.Job.Field;
        field.BringUpToDate(nowMs);
        if (pass.IsStripFinished)
        {
            TurnToNext(work, pass, nowMs);
            return;
        }
        if (vehicle.Activity is not Working) pass.GoOnFrom(nowMs);
        field.PlanStop(pass, nowMs);
        if (pass.CanGoOn || pass.StopsFor == StopCause.Obstacle) TakeUpStrip(work, pass, nowMs);
        else if (!TryEmpty(work, pass, nowMs)) Hold(work, pass, WaitReason.TankFull, nowMs);
    }

    /// <summary>It is at the trailer it has driven to: empties into it, or looks for another if it is gone or can't be used any more.</summary>
    public void ArriveAtTrailer(WorkField work, FieldPass? pass, ImplementId trailer, long nowMs)
    {
        var target = farm.Implement(trailer)!;
        if (farm.Trailers.CanServe(target, vehicle, work) && farm.Trailers.IsBeside(target, vehicle)) vehicle.EmptyInto(trailer, work, pass, nowMs);
        else GoOnAfterEmptying(work, pass, nowMs);
    }

    /// <summary>Its tank is empty or the trailer is full or gone: goes on with its work if it can, otherwise looks for another.</summary>
    public void GoOnAfterEmptying(WorkField work, FieldPass? pass, long nowMs)
    {
        if (pass is not null) GoOn(work, pass, nowMs);
        else Arrive(work, nowMs);
    }

    /// <summary>Its strip is finished: turns to the next, waits for it, or leaves the job.</summary>
    private void TurnToNext(WorkField work, FieldPass pass, long nowMs)
    {
        var field = pass.Job.Field;
        switch (field.GoOn(pass, nowMs))
        {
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
                Arrive(work, nowMs);
                break;
        }
    }

    /// <summary>Goes on with its strip, driving back to it first if it isn't there, or waits there if something is in the way.</summary>
    private void TakeUpStrip(WorkField work, FieldPass pass, long nowMs)
    {
        if (vehicle.Activity is Working && pass.CanGoOn)
        {
            farm.Events.Schedule(pass.StopMs, vehicle);
            return;
        }
        vehicle.Stop(nowMs);
        if (!vehicle.IsAt(pass.StripPose))
        {
            var route = vehicle.RouteTo(new FieldSpot(work.Field, pass.StripPose), nowMs);
            pass.GoOnFrom(nowMs + route.DurationMs);
            EndWait(pass, nowMs);
            vehicle.Drive(work, route, pass, nowMs);
        }
        else if (pass.CanGoOn)
        {
            EndWait(pass, nowMs);
            StartStrip(work, pass, nowMs);
        }
        else Hold(work, pass, WaitReason.Blocked, nowMs);
    }

    /// <summary>
    /// Waits on the field, keeping its strip. The player hears once of a full tank, and of an obstacle that won't soon
    /// be gone.
    /// </summary>
    private void Hold(WorkField work, FieldPass pass, WaitReason reason, long nowMs)
    {
        // Others on the field can wake it without anything having changed for it.
        if (vehicle.Activity is not Standing standing || standing.Reason != reason)
        {
            vehicle.Stop(nowMs);
            vehicle.Stand(work, reason, nowMs, pass);
            if (reason == WaitReason.TankFull) farm.Raise(AlertKind.TankFull, vehicle, work.Field);
        }
        if (reason == WaitReason.Blocked) vehicle.AlertIfBlockedLong(farm.Trailers.ClearMs(pass, vehicle), work.Field, nowMs);
    }

    /// <summary>What it does next is work again, if it has been waiting on its strip.</summary>
    private void EndWait(FieldPass pass, long nowMs)
    {
        if (vehicle.Activity is Standing) pass.WorkingSinceMs = nowMs;
    }

    /// <summary>
    /// Empties its tank if it can: into a trailer that a support vehicle has brought to it, into one that stands on the
    /// field, or by waiting for a support vehicle. False if there is nobody for its grain, or no grain.
    /// </summary>
    private bool TryEmpty(WorkField work, FieldPass? pass, long nowMs)
    {
        if (vehicle.Tank is not { Grams: > 0 }) return false;
        if (farm.Support.TrailerAt(vehicle) is { } trailer)
        {
            vehicle.Stop(nowMs);
            if (pass is not null) EndWait(pass, nowMs);
            vehicle.EmptyInto(trailer, work, pass, nowMs);
            return true;
        }
        if (!farm.Support.IsMet(vehicle) && TryGoToTrailer(work, pass, nowMs)) return true;
        if (!farm.Support.IsSupported(work.Job)) return false;
        if (vehicle.Activity is Standing { Reason: WaitReason.TrailerComing }) return true;
        vehicle.Stop(nowMs);
        vehicle.Stand(work, WaitReason.TrailerComing, nowMs, pass);
        farm.Support.Wake(work.Job);
        return true;
    }

    /// <summary>Drives to the nearest trailer on the field with room, if it has any grain and there is one.</summary>
    private bool TryGoToTrailer(WorkField work, FieldPass? pass, long nowMs)
    {
        if (vehicle.Tank is not { Grams: > 0 }) return false;
        vehicle.Stop(nowMs);
        if (farm.Trailers.NearestFor(vehicle, work, nowMs) is not var (trailer, route)) return false;
        if (pass is not null) EndWait(pass, nowMs);
        vehicle.Drive(work, route, pass, nowMs, trailer);
        return true;
    }

    /// <summary>There is nothing left for it to do. It empties its tank first if it can; otherwise the grain goes with it.</summary>
    private void Finish(WorkField work, long nowMs)
    {
        // If the step isn't under way yet, the job was done before it came.
        if (vehicle.Activity.Step == work)
        {
            if (TryEmpty(work, null, nowMs)) return;
            if (vehicle.Tank is { Grams: > 0 } && vehicle.Steps is not [_, EmptyAtFarmyard, ..]) farm.Raise(AlertKind.LeftWithGrain, vehicle, work.Field);
        }
        vehicle.FinishStep(nowMs);
    }

    /// <summary>The job a step is for, or null if it is done or was removed.</summary>
    private FieldJob? JobOf(WorkField work) => farm.Field(work.Field)!.Job(work.Job);

    /// <summary>Whether the step has ground left for this vehicle. What others have claimed is theirs to finish.</summary>
    private bool HasWork(WorkField work) => JobOf(work) is { HasGroundToClaim: true };

    private List<Implement> WorkingFor(WorkField work) => vehicle.Mounted.Items.Select(i => i.Implement).Where(i => i.Work is not null && !work.SwitchedOff.Contains(i.Id)).ToList();

    /// <summary>Whether it has what the work was planned with, if that matters.</summary>
    private bool HasPlannedImplements(WorkField work)
    {
        var planned = (work.PlannedWith ?? []).Where(i => !work.SwitchedOff.Contains(i)).ToList();
        return planned.Count == 0 || planned.SequenceEqual(WorkingFor(work).Select(i => i.Id));
    }

    /// <summary>Claims a first strip and sets off for it. False if it has to wait, and what for.</summary>
    private bool TryStart(WorkField work, out WaitReason reason, long nowMs)
    {
        var (field, job, implements) = (farm.Field(work.Field)!, JobOf(work)!, new WorkingImplements(WorkingFor(work)));
        if (field.ClaimFirst(job, implements, vehicle.PoseAt(nowMs), out reason) is not { } strip) return false;
        var route = vehicle.RouteTo(new FieldSpot(work.Field, strip.Start), nowMs);
        vehicle.Drive(work, route, field.Start(job, vehicle, implements, strip, nowMs + route.DurationMs), nowMs);
        return true;
    }
}
