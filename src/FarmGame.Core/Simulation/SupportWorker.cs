using FarmGame.Core.Routing;

namespace FarmGame.Core.Simulation;

/// <summary>
/// How a vehicle does its step of supporting a job (07, Support jobs): it waits out of the way, comes to a combine when
/// its tank is full, and brings the grain to the farmyard when its trailer is full or nobody harvests any more.
/// </summary>
internal sealed class SupportWorker(Vehicle vehicle, FarmSimulation farm)
{
    internal SupportWorker(SupportWorker other, Vehicle vehicle, FarmSimulation farm)
        : this(vehicle, farm) => (Meets, StartMs, IsHauling) = (other.Meets, other.StartMs, other.IsHauling);

    /// <summary>The combine it is on its way to or stands at.</summary>
    public VehicleId? Meets { get; private set; }

    /// <summary>Whether it is taking its grain to the farmyard.</summary>
    public bool IsHauling { get; private set; }

    /// <summary>When it started with the step.</summary>
    public long StartMs { get; private set; }

    /// <summary>Whether it is ready for the next combine.</summary>
    public bool IsFree => (vehicle.Activity is Standing { Step: SupportJob } || IsOnWayToWait) && Meets is null && Trailer is not null;

    /// <summary>Whether it is driving to where it waits. A combine can call it on the way.</summary>
    public bool IsOnWayToWait => vehicle.Activity is Driving { Step: SupportJob } && Meets is null && !IsHauling;

    /// <summary>The first trailer it has with room, or null.</summary>
    public FarmImplement? Trailer => vehicle.Trailers().FirstOrDefault(t => !farm.Trailers.IsFull(t));

    /// <summary>It does something else now.</summary>
    public void Reset() => (Meets, StartMs, IsHauling) = (null, 0, false);

    /// <summary>The step is first in the queue.</summary>
    public void Begin(SupportJob step, long nowMs)
    {
        StartMs = nowMs;
        if (vehicle.IsOn(step.Field) || !IsNeeded(step)) Arrive(step, nowMs);
        else DriveToWait(step, farm.SupportWaiting.RouteBeforeCalls(vehicle, step, nowMs), nowMs);
    }

    /// <summary>
    /// Something may have changed on its job while it is on its way: turns to a combine if it would have to before it gets
    /// there, otherwise drives on. It may be early, but doesn't have to look for the way again and again.
    /// </summary>
    public void LookOnTheWay(SupportJob step, Driving driving, long nowMs)
    {
        if (IsFree && farm.Support.NextFor(vehicle, step) is { } call && LeaveMs(call) < driving.EndMs)
        {
            vehicle.Stop(nowMs);
            SetOff(step, call, nowMs);
        }
        else farm.Events.Schedule(driving.EndMs, vehicle);
    }

    /// <summary>It is where it was going, or something has changed on its job: decides what to do now.</summary>
    public void Arrive(SupportJob step, long nowMs)
    {
        var isNeeded = IsNeeded(step);
        if (IsHauling)
        {
            if (vehicle.TryEmptyNext(step, nowMs)) return;
            IsHauling = false;
            if (isNeeded) DriveToWait(step, farm.SupportWaiting.RouteBetweenCalls(vehicle, step, nowMs), nowMs);
            else vehicle.FinishStep(nowMs);
            return;
        }
        if (vehicle.Trailers().Any(farm.Trailers.IsBeingFilled))
        {
            vehicle.Stand(step, WaitReason.Collecting, nowMs);
            return;
        }
        if (Meets is not null && TryCollect(step, nowMs)) return;
        Meets = null;
        if (!vehicle.Trailers().Any() && isNeeded) StandBy(step, WaitReason.NoImplement, nowMs);
        else if (!isNeeded || Trailer is null) Haul(step, nowMs);
        else if (farm.Support.NextFor(vehicle, step) is { } next) Meet(step, next, nowMs);
        else StandBy(step, WaitReason.NothingToCollect, nowMs);
    }

    /// <summary>The combine it stands at has emptied its tank or gives up on it.</summary>
    public void Leave() => Meets = null;

    internal IEnumerable<long> StateToHash() => [Meets?.Value ?? -1, StartMs, IsHauling ? 1 : 0];

    /// <summary>Stays where the combine it meets has stopped or will stop. False if that is elsewhere by now, or the combine doesn't need it any more.</summary>
    private bool TryCollect(SupportJob step, long nowMs)
    {
        var combine = farm.Vehicle(Meets!.Value);
        if (Trailer is null || farm.Support.NeedOf(combine, step.Job) is not { } need || !farm.Support.IsAt(vehicle, need)) return false;
        if (vehicle.Activity is Standing) return true;
        vehicle.Stop(nowMs);
        vehicle.TurnLike(need.Pose);
        vehicle.Stand(step, WaitReason.Collecting, nowMs);
        if (combine.Activity is Standing) farm.Events.Schedule(nowMs, combine);
        return true;
    }

    /// <summary>Sets off so that it gets to the combine when that stops, or at once if it is late. Until then it waits.</summary>
    private void Meet(SupportJob step, SupportCall call, long nowMs)
    {
        var leaveMs = LeaveMs(call);
        if (leaveMs <= nowMs)
        {
            SetOff(step, call, nowMs);
            return;
        }
        StandBy(step, WaitReason.NothingToCollect, nowMs);
        if (vehicle.Activity is Standing) farm.Events.Schedule(leaveMs, vehicle);
    }

    private void SetOff(SupportJob step, SupportCall call, long nowMs)
    {
        Meets = call.Need.Combine;
        vehicle.Drive(step, call.Route, null, nowMs);
        // Somebody else may have to go to the combines it would have gone to.
        farm.Support.Wake(step.Job);
    }

    /// <summary>When a vehicle has to set off to get to a combine when that stops.</summary>
    private static long LeaveMs(SupportCall call) => call.Need.AtMs - call.Route.DurationMs;

    private void DriveToWait(SupportJob step, Route route, long nowMs)
    {
        vehicle.DriveOrArrive(step, route, nowMs);
        if (vehicle.Activity is Driving driving) LookOnTheWay(step, driving, nowMs);
    }

    /// <summary>
    /// Waits where it is, for a combine to need it. If it can't stay there, it drives elsewhere first. The others
    /// on the job share out the combines again when it starts to wait.
    /// </summary>
    private void StandBy(SupportJob step, WaitReason reason, long nowMs)
    {
        var before = vehicle.Activity;
        if (farm.SupportWaiting.HasToMove(vehicle, step, nowMs) && farm.SupportWaiting.RouteBetweenCalls(vehicle, step, nowMs) is { DurationMs: > 0 } route)
        {
            vehicle.Stop(nowMs);
            DriveToWait(step, route, nowMs);
            return;
        }
        vehicle.Stand(step, reason, nowMs);
        if (vehicle.Activity != before) farm.Support.Wake(step.Job);
    }

    private bool IsNeeded(SupportJob step) => farm.IsHarvestQueued(w => w.Job == step.Job);

    /// <summary>Takes what it has to the farmyard. Without any grain, the step is over.</summary>
    private void Haul(SupportJob step, long nowMs)
    {
        if (!vehicle.HasGrain)
        {
            vehicle.FinishStep(nowMs);
            return;
        }
        IsHauling = true;
        vehicle.DriveToYard(step, nowMs);
    }
}
