using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Routing;

namespace FarmGame.Core.Simulation;

/// <summary>
/// Where support vehicles wait until a combine needs them (07, Support jobs): near the harvest, but not in anybody's way
/// and not on ground that the job after the harvest has worked. Has no state of its own.
/// </summary>
internal sealed class SupportWaiting(FarmSimulation farm)
{
    /// <summary>Whether a vehicle has to leave the ground it is on, because somebody is about to work there or the job after the harvest has.</summary>
    public bool HasToMove(Vehicle vehicle, SupportJob step, long nowMs)
    {
        if (vehicle.StaysWhereSent || vehicle.FieldItIsOn is not { } id) return false;
        var (field, pose) = (farm.Field(id)!, vehicle.PoseAt(nowMs));
        if (field.IsInTheWay(pose, nowMs)) return true;
        if (id != step.Field || field.Job(step.Job) is not { } harvest || field.JobAfter(harvest) is not { } next) return false;
        var (along, across) = field.Lines.At(pose.XPx, pose.YPx);
        return !next.IsUnclaimed(along, across);
    }

    /// <summary>The way to where a vehicle is to wait between calls: on harvested ground if there is any.</summary>
    public Route RouteBetweenCalls(Vehicle vehicle, SupportJob step, long nowMs) =>
        HarvestedSpot(vehicle, step, nowMs) is { } spot ? vehicle.RouteTo(spot, nowMs) : RouteBeforeCalls(vehicle, step, nowMs);

    /// <summary>The way to where a vehicle is to wait for its first call: outside the field if there is a place for it.</summary>
    public Route RouteBeforeCalls(Vehicle vehicle, SupportJob step, long nowMs)
    {
        var way = farm.Routes(nowMs).WayInto(step.Field, vehicle.Speeds);
        if (way.FieldBefore is { } edge)
        {
            var fieldBefore = farm.TravelGraph.FieldAt(edge);
            if (farm.Field(fieldBefore)!.Jobs.Count == 0) return vehicle.RouteTo(new FieldSpot(fieldBefore, new VehiclePose(edge.X + 0.5, edge.Y + 0.5, 0, 0, false)), nowMs);
            if (HarvestedSpot(vehicle, step, nowMs) is { } spot) return vehicle.RouteTo(spot, nowMs);
        }
        return vehicle.RouteToRoadOf(way, nowMs);
    }

    /// <summary>
    /// A spot on the newest finished pass of a harvest, as near along it as possible and apart from everything else that
    /// stands there. Further back if that pass has no room. Null if there is no such ground that nobody else has claimed.
    /// </summary>
    private FieldSpot? HarvestedSpot(Vehicle vehicle, SupportJob step, long nowMs)
    {
        var field = farm.Field(step.Field)!;
        if (field.Job(step.Job) is not { } harvest) return null;
        field.BringUpToDate(nowMs);
        var lines = field.Lines;
        var pass = field.WidestPassMetres(harvest) * lines.UnitsPerMetre;
        var finishedTo = Math.Min(harvest.FinishedTo, lines.Whole.AcrossTo);
        var next = field.JobAfter(harvest);
        var taken = TakenOn(step.Field, vehicle).ToList();
        var pose = vehicle.PoseAt(nowMs);
        var from = Math.Clamp(lines.At(pose.XPx, pose.YPx).Along, lines.Whole.AlongFrom, lines.Whole.AlongTo);
        var spacing = farm.SupportRules.BehindMetres * lines.UnitsPerMetre;
        for (var i = 0; i < farm.SupportRules.GapPasses; i++)
        {
            var across = finishedTo - (i + 0.5) * pass;
            if (across < lines.Whole.AcrossFrom) return null;
            for (var away = 0; from - away * spacing >= lines.Whole.AlongFrom || from + away * spacing < lines.Whole.AlongTo; away++)
            foreach (var side in (ReadOnlySpan<int>)[1, -1])
            {
                var along = from + side * away * spacing;
                if (next?.IsUnclaimed(along, across) == false) continue;
                var (x, y) = lines.PointAt(along, across);
                if (!field.Has(x, y) || farm.TravelGraph.CellAt((int)x, (int)y) < 0) continue;
                var spot = pose with { XPx = x, YPx = y, IsWorking = false };
                if (!field.IsInTheWay(spot, nowMs) && taken.TrueForAll(t => IsApart(t, spot))) return new FieldSpot(step.Field, spot);
            }
        }
        return null;
    }

    /// <summary>What stands on a field, and where other support vehicles are about to.</summary>
    private IEnumerable<VehiclePose> TakenOn(FieldId field, Vehicle except) => farm.Trailers.ObstaclesOn(field, except).Select(o => o.Pose)
        .Concat(farm.Vehicles.Where(v => v != except).Select(v => v.Activity).OfType<Driving>().Where(d => d.Step is SupportJob).Select(d => d.Route.PoseAt(d.Route.DurationMs)));

    private bool IsApart(VehiclePose one, VehiclePose other)
    {
        double dx = one.XPx - other.XPx, dy = one.YPx - other.YPx, apartPx = farm.SupportRules.BesideMetres / farm.World.MetresPerPixel;
        return dx * dx + dy * dy >= apartPx * apartPx;
    }
}
