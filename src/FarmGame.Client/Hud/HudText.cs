using System.Globalization;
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

    /// <summary>When a step ends if it is under way, otherwise when it starts.</summary>
    public static string When(FieldStep step, FarmSimulation simulation)
    {
        var now = simulation.DateAt(simulation.NowMs);
        return step.StartMs <= simulation.NowMs
            ? $"done {When(simulation.DateAt(step.EndMs), now)}"
            : When(simulation.DateAt(step.StartMs), now);
    }
}
