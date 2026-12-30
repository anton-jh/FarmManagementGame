using FarmGame.Core.Grain;
using FarmGame.Core.Routing;

namespace FarmGame.Core.Simulation;

/// <summary>
/// How a vehicle takes its grain to the farmyard (07, Unloading in turn): it drives there, waits in line on the road and
/// empties one load after another at the bin site. A step of its own or part of supporting a job.
/// </summary>
internal sealed class UnloadWorker(Vehicle vehicle, FarmSimulation farm)
{
    internal UnloadWorker(Vehicle vehicle, FarmSimulation farm, Approach? approach)
        : this(vehicle, farm) => Approach = approach;

    /// <summary>The road it comes by, from when it sets off until it is done.</summary>
    public Approach? Approach { get; private set; }

    /// <summary>Whether it is on its way to unload, waits for its turn or unloads.</summary>
    public bool IsUnderWay => Approach is not null;

    private bool IsInLine => farm.BinSite.IsInLine(vehicle.Id);

    /// <summary>Sets off with its grain.</summary>
    public void Begin(VehicleStep step, long nowMs)
    {
        var route = vehicle.RouteToYard(nowMs);
        Approach = new Approach(route, farm.TravelGraph);
        vehicle.Drive(step, route, null, nowMs);
        farm.BinSite.Expect();
    }

    /// <summary>It does something else now. Its turn goes to the next.</summary>
    public void Reset()
    {
        if (!IsUnderWay) return;
        Approach = null;
        farm.BinSite.Leave(vehicle.Id);
    }

    /// <summary>It is where it joins the line or stops in it, has come to the bin site, or has emptied a load.</summary>
    /// <returns>Whether it is done.</returns>
    public bool GoOn(long nowMs)
    {
        if (!IsInLine) farm.BinSite.Join(vehicle.Id, Approach!);
        var step = vehicle.Activity.Step!;
        if (vehicle.Activity is Driving driving)
        {
            if (nowMs < NextMs(driving))
            {
                farm.Events.Schedule(NextMs(driving), vehicle);
                return false;
            }
            if (!IsItsTurn)
            {
                var leftMetres = Approach!.LeftAt(nowMs - driving.StartMs);
                vehicle.Stop(nowMs);
                vehicle.Begin(new InLine(nowMs, step, Approach, leftMetres, leftMetres, nowMs, vehicle.Speeds.RoadKmPerHour), null);
                return false;
            }
        }
        vehicle.Stop(nowMs);
        if (TryEmptyNext(step, nowMs)) return false;
        Reset();
        return true;
    }

    /// <summary>Somebody has set off, joined or left the line.</summary>
    public void LineChanged(long nowMs)
    {
        if (!IsUnderWay) return;
        if (vehicle.Activity is InLine waiting) MoveUp(waiting, nowMs);
        else if (vehicle.Activity is Driving driving) farm.Events.Schedule(Math.Max(nowMs, NextMs(driving)), vehicle);
    }

    private bool IsItsTurn => farm.BinSite.PlaceOf(vehicle.Id) == 0;

    /// <summary>When it joins the line, or gets to its place if it has one.</summary>
    private long NextMs(Driving driving) => driving.StartMs + Approach!.MsAt(IsInLine ? farm.BinSite.PlaceOf(vehicle.Id) : farm.BinSite.JoinsAtMetres(Approach));

    /// <summary>Drives on to its place. If that is at the bin site, it unloads when it arrives. It never backs up: with its place behind it or further back than its road goes, it stays where it is.</summary>
    private void MoveUp(InLine waiting, long nowMs)
    {
        var leftMetres = waiting.LeftAt(nowMs);
        var toMetres = Math.Min(farm.BinSite.PlaceOf(vehicle.Id), leftMetres);
        if (toMetres == waiting.ToMetres && !IsItsTurn) return;
        var moving = waiting with { FromMetres = leftMetres, ToMetres = toMetres, MovesMs = nowMs };
        vehicle.MoveUp(moving, IsItsTurn ? moving.ArrivesMs : null);
    }

    /// <summary>Starts with the next load. False if there is none left.</summary>
    private bool TryEmptyNext(VehicleStep step, long nowMs)
    {
        foreach (var (trailer, load) in vehicle.Loads())
        {
            var transfer = new GrainTransfer(load.Grain, farm.BinSite.Grain, load.UnloadGramsPerSecond, nowMs);
            GrainTransfer.PlanInto(farm.BinSite.Grain, [transfer], nowMs);
            vehicle.Begin(new Emptying(nowMs, step, transfer, null, trailer, null), transfer.EndMs);
            return true;
        }
        return false;
    }
}
