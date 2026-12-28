using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Routing;

namespace FarmGame.Core.Simulation;

/// <summary>
/// What stands on the fields: the trailers combines can empty into (07, Emptying combines), and what is in the way of
/// work (07, Blocking). Has no state of its own; the vehicles and implements know where they are.
/// </summary>
internal sealed class FieldTrailers(FarmSimulation farm)
{
    /// <summary>What a vehicle's place may be off by and still count as beside the trailer.</summary>
    private const double ToleranceMetres = 0.5;

    /// <summary>What stands on a field and is in a vehicle's way there. A support vehicle that has come for its grain isn't.</summary>
    public IEnumerable<FieldSpot> ObstaclesOn(FieldId field, Vehicle to)
    {
        foreach (var implement in farm.Implements)
            if (implement.LeftAt is { } spot && spot.Field == field) yield return spot;
        foreach (var vehicle in farm.Vehicles)
            if (vehicle != to && vehicle.Meets != to.Id && vehicle.StandsAt is { } spot && spot.Field == field) yield return spot;
    }

    /// <summary>When what a vehicle has to stop for will probably have left, or null if nobody knows.</summary>
    public long? ClearMs(FieldPass pass, Vehicle blocked)
    {
        var field = pass.Job.Field.Pixels.Field.Id;
        bool IsInTheWay(FieldSpot? spot) => spot is not null && spot.Field == field && pass.IsStoppedBy(spot.Pose);
        var clearMs = farm.NowMs;
        foreach (var implement in farm.Implements)
        {
            if (!IsInTheWay(implement.LeftAt)) continue;
            if (farm.AttacherOf(implement.Implement.Id) is not { Activity: ChangingImplement change }) return null;
            clearMs = Math.Max(clearMs, change.EndMs);
        }
        foreach (var vehicle in farm.Vehicles)
        {
            if (vehicle == blocked || !IsInTheWay(vehicle.StandsAt)) continue;
            long? leavesMs = vehicle.Activity switch
            {
                Emptying emptying => emptying.Transfer.EndMs,
                ChangingImplement { Step: AttachImplement } change => change.EndMs,
                Standing { Step: WaitUntil wait } => wait.UntilMs,
                // It drives off as soon as it knows.
                Standing { Step: SupportJob } when vehicle.Meets is null && !vehicle.StaysWhereSent => farm.NowMs,
                Standing { Reason: WaitReason.Collecting } => farm.Support.LeavesMs(vehicle),
                Standing { Reason: WaitReason.OtherWorkFirst, Pass: { } waiting } => waiting.Job.Field.ReadyMs(waiting),
                _ => null,
            };
            if (leavesMs is not { } ms) return null;
            clearMs = Math.Max(clearMs, ms);
        }
        return clearMs;
    }

    /// <summary>Where a trailer stands on a field for any combine to come to, or null if it doesn't: left there and not just being attached, or with a tractor that was sent there.</summary>
    private FieldSpot? OpenSpotOf(FarmImplement trailer) => trailer.Load is null || farm.AttacherOf(trailer.Implement.Id) is not null ? null : trailer.LeftAt ?? (farm.HolderOf(trailer.Implement.Id) is { IsAtChosenSpot: true } holder ? holder.StandsAt : null);

    /// <summary>Where a trailer stands on a field and can be filled, also by a combine that its tractor has come to.</summary>
    private FieldSpot? SpotOf(FarmImplement trailer) => OpenSpotOf(trailer) ?? (farm.HolderOf(trailer.Implement.Id) is { Support.Meets: not null } holder ? holder.StandsAt : null);

    /// <summary>Whether a trailer has no room worth coming for.</summary>
    public bool IsFull(FarmImplement trailer) => LoadOf(trailer) is { CapacityGrams: { } capacity } load && load.Grams >= capacity * farm.SupportRules.FullShare;

    /// <summary>What is on a trailer now, or null if it isn't one.</summary>
    public GrainContainer? LoadOf(FarmImplement trailer)
    {
        foreach (var filler in FillersOf(trailer)) ((Emptying)filler.Activity).Transfer.BringUpToDate(farm.NowMs);
        return trailer.Load;
    }

    /// <summary>Whether a vehicle has got to a trailer, which may have moved meanwhile.</summary>
    public bool IsBeside(FarmImplement trailer, Vehicle vehicle)
    {
        if (OpenSpotOf(trailer) is not { } spot) return false;
        var pose = vehicle.PoseAt(farm.NowMs);
        double dx = pose.XPx - spot.Pose.XPx, dy = pose.YPx - spot.Pose.YPx, reachPx = (farm.SupportRules.BesideMetres + ToleranceMetres) / farm.World.MetresPerPixel;
        return dx * dx + dy * dy <= reachPx * reachPx;
    }

    /// <summary>Whether a vehicle can empty into a trailer now for its job. A trailer serves one job at a time.</summary>
    public bool CanServe(FarmImplement trailer, Vehicle vehicle, WorkField work) =>
        OpenSpotOf(trailer)?.Field == work.Field && !IsFull(trailer) && UsersOf(trailer).All(u => u == vehicle || (u.Activity.Step as WorkField)?.Job == work.Job);

    /// <summary>The trailer with room that is nearest by driving distance, and the way there. The first in the config's order if several are as near.</summary>
    public (ImplementId Trailer, Route Route)? NearestFor(Vehicle vehicle, WorkField work, long nowMs)
    {
        (ImplementId Trailer, Route Route)? nearest = null;
        foreach (var trailer in farm.Implements)
        {
            if (!CanServe(trailer, vehicle, work)) continue;
            var route = vehicle.RouteTo(new FieldSpot(work.Field, BesideOf(trailer, vehicle)), nowMs);
            if (nearest is null || route.DurationMs < nearest.Value.Route.DurationMs) nearest = (trailer.Implement.Id, route);
        }
        return nearest;
    }

    /// <summary>Whether a vehicle is emptying into the trailer right now.</summary>
    public bool IsBeingFilled(FarmImplement trailer) => FillersOf(trailer).Any();

    /// <summary>
    /// Plans again how grain flows into a trailer, after a vehicle has started or stopped emptying into it or the trailer
    /// has come or gone. If it is gone, those that were emptying into it find out now.
    /// </summary>
    public void PlanFilling(FarmImplement trailer, long nowMs)
    {
        var fillers = FillersOf(trailer).ToList();
        var transfers = fillers.Select(v => ((Emptying)v.Activity).Transfer).ToList();
        if (SpotOf(trailer) is { } spot)
        {
            GrainTransfer.PlanInto(trailer.Load!, transfers, nowMs);
            farm.WakeVehiclesWaitingFor((vehicle, step) => vehicle.Activity is Standing { Reason: WaitReason.TankFull or WaitReason.TrailerComing } && step is WorkField work && work.Field == spot.Field);
        }
        else transfers.ForEach(t => t.Restart(nowMs));
        for (var i = 0; i < fillers.Count; i++) farm.Events.Schedule(transfers[i].EndMs, fillers[i]);
        farm.WakeVehiclesWaitingFor((vehicle, step) =>
            step is AttachImplement attach && attach.Implement == trailer.Implement.Id || step is WaitForTrailer or SupportJob && vehicle.Mounted.Has(trailer.Implement.Id));
    }

    /// <summary>In the vehicles' order.</summary>
    private IEnumerable<Vehicle> FillersOf(FarmImplement trailer) => farm.Vehicles.Where(v => v.Activity is Emptying { Into: { } into } && into == trailer.Implement.Id);

    /// <summary>Those that empty into it or are on their way to.</summary>
    private IEnumerable<Vehicle> UsersOf(FarmImplement trailer) =>
        FillersOf(trailer).Concat(farm.Vehicles.Where(v => v.Activity is Driving { ToTrailer: { } to } && to == trailer.Implement.Id));

    /// <summary>Beside the trailer, on the side where fewer vehicles are or go to, if that is still on the field.</summary>
    private VehiclePose BesideOf(FarmImplement trailer, Vehicle vehicle)
    {
        var spot = OpenSpotOf(trailer)!;
        var side = UsersOf(trailer).Count(u => u != vehicle) % 2 == 0 ? 1 : -1;
        var distancePx = farm.SupportRules.BesideMetres / farm.World.MetresPerPixel;
        foreach (var way in (ReadOnlySpan<int>)[side, -side])
        {
            var pose = spot.Pose with { XPx = spot.Pose.XPx - way * spot.Pose.DirectionY * distancePx, YPx = spot.Pose.YPx + way * spot.Pose.DirectionX * distancePx };
            if (farm.Field(spot.Field)!.Has(pose.XPx, pose.YPx)) return pose;
        }
        return spot.Pose;
    }
}
