namespace FarmGame.Core.Simulation;

/// <summary>
/// How a vehicle does its step of supporting a job (07, Support jobs): it waits by the road, comes to a combine when its
/// tank is full, and brings the grain to the farmyard when its trailer is full or nobody harvests any more.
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

    /// <summary>Whether it stands ready for the next combine.</summary>
    public bool IsFree => vehicle.Activity is Standing { Step: SupportJob } && Meets is null && Trailer is not null;

    /// <summary>The first trailer it has with room, or null.</summary>
    public FarmImplement? Trailer => vehicle.Trailers().FirstOrDefault(t => !farm.Trailers.IsFull(t));

    /// <summary>It does something else now.</summary>
    public void Reset() => (Meets, StartMs, IsHauling) = (null, 0, false);

    /// <summary>The step is first in the queue.</summary>
    public void Begin(SupportJob step, long nowMs)
    {
        StartMs = nowMs;
        if (vehicle.IsOn(step.Field) || !IsNeeded(step)) Arrive(step, nowMs);
        else vehicle.DriveToEntrance(step, step.Field, nowMs);
    }

    /// <summary>It is where it was going, or something has changed on its job: decides what to do now.</summary>
    public void Arrive(SupportJob step, long nowMs)
    {
        var isNeeded = IsNeeded(step);
        if (IsHauling)
        {
            if (vehicle.TryEmptyNext(step, nowMs)) return;
            IsHauling = false;
            if (isNeeded) vehicle.DriveToEntrance(step, step.Field, nowMs);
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
        if (!vehicle.Trailers().Any() && isNeeded) vehicle.StandOffField(step, WaitReason.NoImplement, nowMs);
        else if (!isNeeded || Trailer is null) Haul(step, nowMs);
        else if (farm.Support.NextFor(vehicle, step) is { } next) Meet(step, next, nowMs);
        else StandBy(step, nowMs);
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

    /// <summary>Sets off so that it gets to the combine when that stops, or at once if it is late. Until then it waits off the field.</summary>
    private void Meet(SupportJob step, SupportCall call, long nowMs)
    {
        var leaveMs = call.Need.AtMs - call.Route.DurationMs;
        if (leaveMs <= nowMs)
        {
            Meets = call.Need.Combine;
            vehicle.Drive(step, call.Route, null, nowMs);
            // Somebody else may have to go to the combines it would have gone to.
            farm.Support.Wake(step.Job);
            return;
        }
        StandBy(step, nowMs);
        if (vehicle.Activity is Standing) farm.Events.Schedule(leaveMs, vehicle);
    }

    /// <summary>Waits off the field for a combine to need it. The others on the job share out the combines again when it starts to.</summary>
    private void StandBy(SupportJob step, long nowMs)
    {
        var before = vehicle.Activity;
        vehicle.StandOffField(step, WaitReason.NothingToCollect, nowMs);
        if (vehicle.Activity is Standing && vehicle.Activity != before) farm.Support.Wake(step.Job);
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
        vehicle.DriveToBinSite(step, nowMs);
    }
}
