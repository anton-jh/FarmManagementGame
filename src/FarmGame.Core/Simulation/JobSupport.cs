using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Routing;

namespace FarmGame.Core.Simulation;

/// <summary>A combine that has to empty its tank, or will have to at the end of what it works now.</summary>
/// <param name="AtMs">When it stops or has stopped.</param>
/// <param name="Pose">Where.</param>
internal readonly record struct SupportNeed(VehicleId Combine, FieldId Field, long AtMs, VehiclePose Pose, bool IsStanding);

/// <summary>A combine that a support vehicle is to go to, and the way there.</summary>
internal readonly record struct SupportCall(SupportNeed Need, Route Route);

/// <summary>
/// Which support vehicle goes to which combine (07, Support jobs). The combine that is full first is served first, by the
/// free vehicle that gets there soonest. The vehicles know whom they meet; this only remembers the routes it has found at
/// the current time, because every vehicle on the job asks for the same ones
/// and they often wait in the same place.
/// </summary>
internal sealed class JobSupport(FarmSimulation farm)
{
    /// <summary>What a support vehicle's place may be off by.</summary>
    private const double ToleranceMetres = 2;

    private readonly Dictionary<(RouteStart From, FieldSpot To), Route> _routes = [];
    private long _routesAtMs;

    /// <summary>Lets the vehicles that support a job look again.</summary>
    public void Wake(JobId job)
    {
        farm.WakeVehiclesWaitingFor((_, step) => step is SupportJob support && support.Job == job);
        foreach (var vehicle in farm.Vehicles)
            if (vehicle.Support.IsOnWayToWait && vehicle.Activity.Step is SupportJob support && support.Job == job) farm.Events.Schedule(farm.NowMs, vehicle);
    }

    /// <summary>Whether anybody with a trailer supports a job now.</summary>
    public bool IsSupported(JobId job) => farm.Vehicles.Any(v => v.Activity.Step is SupportJob support && support.Job == job && v.Trailers().Any());

    /// <summary>Whether a support vehicle is with a combine or on its way there.</summary>
    public bool IsMet(Vehicle combine) => farm.Vehicles.Any(v => v.Support.Meets == combine.Id);

    /// <summary>The trailer that a support vehicle has brought to where a combine is now, if there is one with room.</summary>
    public ImplementId? TrailerAt(Vehicle combine)
    {
        foreach (var vehicle in farm.Vehicles)
            if (vehicle.Support.Meets == combine.Id && vehicle.Activity is Standing && vehicle.Support.Trailer is { } trailer && IsNear(vehicle, combine.PoseAt(farm.NowMs)))
                return trailer.Implement.Id;
        return null;
    }

    /// <summary>What a combine on a job needs support for, or null if it doesn't yet.</summary>
    public SupportNeed? NeedOf(Vehicle combine, JobId job) => combine.Activity switch
    {
        Standing { Step: WorkField work, Reason: WaitReason.TankFull or WaitReason.TrailerComing } standing when work.Job == job =>
            new SupportNeed(combine.Id, work.Field, standing.GrainWaitsSinceMs!.Value, combine.PoseAt(farm.NowMs), true),
        Working { Step: WorkField work, Pass: { StopsFor: StopCause.TankFull } pass } when work.Job == job =>
            new SupportNeed(combine.Id, work.Field, pass.StopMs, pass.StopPose, false),
        Driving { ToTrailer: null, Step: WorkField work, Pass: { StopsFor: StopCause.TankFull } pass } when work.Job == job =>
            new SupportNeed(combine.Id, work.Field, pass.StopMs, pass.StopPose, false),
        _ => null,
    };

    /// <summary>
    /// Where a trailer stands for a combine: beside it on finished ground, or behind it if there is none. Then the
    /// combine has to have stopped already, so that the trailer isn't in its way; until then this is null.
    /// </summary>
    public FieldSpot? SpotFor(SupportNeed need)
    {
        var field = farm.Field(need.Field)!;
        var pose = need.Pose;
        var besidePx = farm.SupportRules.BesideMetres / farm.World.MetresPerPixel;
        foreach (var side in (ReadOnlySpan<int>)[1, -1])
        {
            var beside = pose with { XPx = pose.XPx - side * pose.DirectionY * besidePx, YPx = pose.YPx + side * pose.DirectionX * besidePx };
            if (field.Has(beside.XPx, beside.YPx) && !farm.Ground[(int)beside.XPx, (int)beside.YPx].IsStandingCrop()) return new FieldSpot(need.Field, beside);
        }
        if (!need.IsStanding) return null;
        var behindPx = farm.SupportRules.BehindMetres / farm.World.MetresPerPixel;
        var behind = pose with { XPx = pose.XPx - pose.DirectionX * behindPx, YPx = pose.YPx - pose.DirectionY * behindPx };
        return new FieldSpot(need.Field, field.Has(behind.XPx, behind.YPx) ? behind : pose);
    }

    /// <summary>Whether a support vehicle is where it has to be for a need.</summary>
    public bool IsAt(Vehicle vehicle, SupportNeed need) => IsNear(vehicle, need.Pose);

    /// <summary>The combine that a free vehicle is to go to next, or null if there is none for it.</summary>
    public SupportCall? NextFor(Vehicle vehicle, SupportJob step)
    {
        var needs = farm.Vehicles.Where(v => !IsMet(v)).Select(v => NeedOf(v, step.Job)).OfType<SupportNeed>().OrderBy(n => n.AtMs).ThenBy(n => n.Combine).ToList();
        if (needs.Count == 0) return null;
        var free = farm.Vehicles.Where(v => v == vehicle || v.Support.IsFree && v.Activity.Step is SupportJob other && other.Job == step.Job).ToList();
        foreach (var need in needs)
        {
            if (SpotFor(need) is not { } spot) continue;
            // The first in the vehicles' order if several are as fast.
            var (soonest, route) = free.Select(v => (Vehicle: v, Route: RouteOf(v, spot))).MinBy(r => r.Route.DurationMs);
            if (soonest == vehicle) return new SupportCall(need, route);
            free.Remove(soonest);
        }
        return null;
    }

    /// <summary>A combine is done with the support vehicle that stands at it, if there is one.</summary>
    public void Release(Vehicle combine)
    {
        foreach (var vehicle in farm.Vehicles)
            if (vehicle.Support.Meets == combine.Id) vehicle.Support.Leave();
    }

    /// <summary>When a support vehicle that stands at a combine will probably leave, or null if nobody knows.</summary>
    public long? LeavesMs(Vehicle vehicle)
    {
        if (vehicle.Support.Meets is not { } id || farm.Vehicle(id) is not { Tank: { } tank } combine) return null;
        if (combine.Activity is Emptying emptying) return emptying.Transfer.EndMs;
        var startMs = (combine.Activity as Working)?.Pass?.StopMs ?? farm.NowMs;
        return startMs + tank.CapacityGrams!.Value * 1000 / combine.UnloadGramsPerSecond;
    }

    /// <summary>From where a vehicle is now. The ground doesn't change while the vehicles act at one time, so neither does the route.</summary>
    private Route RouteOf(Vehicle vehicle, FieldSpot spot)
    {
        if (_routesAtMs != farm.NowMs) _routes.Clear();
        _routesAtMs = farm.NowMs;
        var key = (vehicle.RouteStart, spot);
        if (!_routes.TryGetValue(key, out var route)) _routes.Add(key, route = vehicle.RouteTo(spot, farm.NowMs));
        return route;
    }

    private bool IsNear(Vehicle vehicle, VehiclePose pose)
    {
        var at = vehicle.PoseAt(farm.NowMs);
        double dx = at.XPx - pose.XPx, dy = at.YPx - pose.YPx;
        var reachPx = (Math.Max(farm.SupportRules.BesideMetres, farm.SupportRules.BehindMetres) + ToleranceMetres) / farm.World.MetresPerPixel;
        return dx * dx + dy * dy <= reachPx * reachPx;
    }
}
