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

    /// <summary>The way to where a vehicle is to wait for its first call: on the way in to where the harvest is, outside the field if there is a place for it.</summary>
    public Route RouteBeforeCalls(Vehicle vehicle, SupportJob step, long nowMs)
    {
        var way = farm.Routes(nowMs).WayInto(step.Field, CellsAtFront(step, nowMs), vehicle.Speeds);
        if (way.FieldBefore is { } edge)
        {
            var fieldBefore = farm.TravelGraph.FieldAt(edge);
            if (farm.Field(fieldBefore)!.Jobs.Count == 0) return vehicle.RouteTo(new FieldSpot(fieldBefore, new VehiclePose(edge.X + 0.5, edge.Y + 0.5, 0, 0, false)), nowMs);
            if (HarvestedSpot(vehicle, step, nowMs) is { } spot) return vehicle.RouteTo(spot, nowMs);
        }
        return vehicle.RouteToRoadOf(way, nowMs);
    }

    /// <summary>How far a harvest has got across its field.</summary>
    /// <param name="FinishedTo">How far across all ground is finished.</param>
    /// <param name="Pass">How far across a pass of the widest combine reaches.</param>
    private readonly record struct Front(FieldJob Harvest, long FinishedTo, double Pass);

    /// <summary>Null if the harvest is gone.</summary>
    private Front? FrontOf(SupportJob step, long nowMs)
    {
        var field = farm.Field(step.Field)!;
        if (field.Job(step.Job) is not { } harvest) return null;
        field.BringUpToDate(nowMs);
        return new Front(harvest, Math.Min(harvest.FinishedTo, field.Lines.Whole.AcrossTo), field.WidestPassMetres(harvest) * field.Lines.UnitsPerMetre);
    }

    /// <summary>The travel graph's cells around where a harvest is: its newest finished passes and the next one to finish.</summary>
    private HashSet<int> CellsAtFront(SupportJob step, long nowMs)
    {
        var cells = new HashSet<int>();
        if (FrontOf(step, nowMs) is not { } front) return cells;
        var from = front.FinishedTo - (long)(farm.SupportRules.GapPasses * front.Pass);
        foreach (var pixel in farm.Field(step.Field)!.Lines.Between(from, front.FinishedTo + (long)front.Pass))
        {
            var (y, x) = Math.DivRem(pixel, farm.World.WidthPx);
            if (farm.TravelGraph.CellAt(x, y) is var cell and >= 0) cells.Add(cell);
        }
        return cells;
    }

    /// <summary>
    /// A spot on the newest finished pass of a harvest, as near along it as possible and apart from everything else that
    /// stands there. Further back if that pass has no room. Null if there is no such ground that nobody else has claimed.
    /// </summary>
    private FieldSpot? HarvestedSpot(Vehicle vehicle, SupportJob step, long nowMs)
    {
        if (FrontOf(step, nowMs) is not var (harvest, finishedTo, pass)) return null;
        var field = farm.Field(step.Field)!;
        var lines = field.Lines;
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
