using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>A time in which a vehicle has the same implements attached.</summary>
/// <param name="EndMs">Null if it keeps them for as long as anybody knows.</param>
public sealed record ImplementPeriod(string Names, long StartMs, long? EndMs)
{
    /// <summary>All of them for a vehicle, in time order. Times without any implement are left out, and there are none for a vehicle the forecast doesn't know yet.</summary>
    public static List<ImplementPeriod> Of(VehicleId vehicle, Forecast forecast)
    {
        var periods = new List<ImplementPeriod>();
        if (forecast.AtStart(vehicle) is not { Mounted: var mounted }) return periods;
        var startMs = forecast.StartMs;
        foreach (var entry in forecast.Of(vehicle))
        {
            if (entry.After.Mounted.Equals(mounted) || entry.EndMs is not { } changedMs) continue;
            Add(changedMs);
            (mounted, startMs) = (entry.After.Mounted, changedMs);
        }
        Add(null);
        return periods;

        void Add(long? endMs)
        {
            if (mounted.Items.Count > 0) periods.Add(new ImplementPeriod(HudText.Names(mounted.Items), startMs, endMs));
        }
    }
}
