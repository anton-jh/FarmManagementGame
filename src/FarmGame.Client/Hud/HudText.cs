using System.Globalization;
using FarmGame.Client.Orders;
using FarmGame.Client.Overlays;
using FarmGame.Core.Ground;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>How the interface words times, speeds and names.</summary>
public static class HudText
{
    private static readonly CultureInfo English = CultureInfo.InvariantCulture;

    public static string DateTime(DateTime time) => time.ToString("ddd d MMM, HH:mm", English);

    public static string Date(DateTime time) => time.ToString("ddd d MMM", English);

    public static string Time(DateTime time) => time.ToString("HH:mm", English);

    /// <summary>The time alone when it is on the same day as now, otherwise with its date.</summary>
    public static string When(DateTime time, DateTime now) => time.Date == now.Date ? Time(time) : DateTime(time);

    public static string Percent(double share) => string.Create(English, $"{Math.Floor(share * 100):0} %");

    public static string Hectares(double hectares) => string.Create(English, $"{hectares:0.0} ha");

    public static string Speed(int speed) => speed switch
    {
        0 => "Pause",
        < 60 => $"{speed}×",
        < 3600 => $"{speed / 60} min/s",
        < 86400 => $"{speed / 3600} h/s",
        _ => $"{speed / 86400} day/s",
    };

    public static string Name(Overlay overlay) => overlay switch
    {
        Overlay.None => "None",
        Overlay.GroundCover => "Ground cover",
        Overlay.Height => "Height",
        _ => throw new ArgumentOutOfRangeException(nameof(overlay), overlay, null),
    };

    public static string Name(GroundCover cover) => cover switch
    {
        GroundCover.Unfarmed => "Not a field",
        GroundCover.Stubble => "Stubble",
        GroundCover.Cultivated => "Cultivated",
        GroundCover.Drilled => "Drilled",
        GroundCover.YoungCrop => "Young crop",
        GroundCover.RipeCrop => "Ripe crop",
        _ => throw new ArgumentOutOfRangeException(nameof(cover), cover, null),
    };

    public static string Name(VehicleStep step, FarmSimulation simulation) => step switch
    {
        WorkField work => FieldName(work, simulation),
        DriveToFarmyard => "Farmyard",
        _ => throw new ArgumentException($"Unknown step {step.GetType().Name}.", nameof(step)),
    };

    /// <summary>What a vehicle is doing now, in a few words.</summary>
    public static string Doing(Vehicle vehicle, FarmSimulation simulation) => vehicle.Activity switch
    {
        Working { Step: { } step } => $"Working {Name(step, simulation)}",
        Driving { Step: { } step } => $"Driving to {Name(step, simulation)}",
        Driving => "Driving to the road",
        Standing { Step: { } step } => $"Waiting for {Name(step, simulation)}",
        Standing => "Nothing to do",
        var other => throw new ArgumentException($"Unknown activity {other.GetType().Name}.", nameof(vehicle)),
    };

    /// <summary>When an activity will be over, if that is certain by now.</summary>
    public static long? EndMs(Activity activity) => activity switch
    {
        Working working => working.EndMs,
        Driving driving => driving.EndMs,
        _ => null,
    };

    /// <summary>When the forecast has a step start, or finish if it is under way or only a drive.</summary>
    public static (string Text, bool IsAlert) StepTime(VehicleStep step, Vehicle vehicle, PlayerOrders orders, FarmSimulation simulation)
    {
        if (!orders.IsForecastCurrent) return ("…", false);
        var entries = orders.Forecast!.Of(vehicle.Id);
        var now = simulation.DateAt(simulation.NowMs);
        string At(long ms) => When(simulation.DateAt(ms), now);
        foreach (var entry in entries)
        {
            if (entry.Step != step.Id) continue;
            if (entry is { Kind: ForecastKind.Wait, EndMs: null }) return ("Not ready", true);
            if (entry.Kind == ForecastKind.Work)
                return (entry.StartMs > simulation.NowMs ? At(entry.StartMs) : entry.EndMs is { } doneMs ? $"done {At(doneMs)}" : "", false);
            if (step is DriveToFarmyard && entry.EndMs is { } arrivesMs) return (At(arrivesMs), false);
        }
        return (entries.Count > 0 && entries[^1].EndMs is null ? "Unknown" : "", false);
    }

    private static string FieldName(WorkField work, FarmSimulation simulation) => simulation.Field(work.Field)!.Pixels.Field.Name;
}
