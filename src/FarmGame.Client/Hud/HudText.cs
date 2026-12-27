using System.Globalization;
using FarmGame.Client.Orders;
using FarmGame.Client.Overlays;
using FarmGame.Core.FieldWork;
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

    public static string Metres(double metres) => string.Create(English, $"{metres:0.#} m");

    public static string KmPerHour(double speed) => string.Create(English, $"{speed:0.#} km/h");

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

    public static string Name(ImplementKind kind) => kind switch
    {
        ImplementKind.Tillage => "Tillage",
        ImplementKind.Seeding => "Seeding",
        ImplementKind.Harvesting => "Harvesting",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static string Name(VehicleStep step, FarmSimulation simulation) => step switch
    {
        WorkField work => $"{FieldName(work, simulation)}, {Name(work.Kind).ToLowerInvariant()}",
        AttachImplement attach => $"Attach {ImplementName(attach, simulation)}",
        DetachImplement => "Detach implement",
        DriveToFarmyard => "Drive to farmyard",
        _ => throw new ArgumentException($"Unknown step {step.GetType().Name}.", nameof(step)),
    };

    /// <summary>What a vehicle is doing now, in a few words.</summary>
    public static string Doing(Vehicle vehicle, FarmSimulation simulation) => vehicle.Activity switch
    {
        Working { Step: WorkField work } => $"Working {FieldName(work, simulation)}",
        Driving { Step: var step } => DrivingFor(step, simulation),
        Standing { Step: { } step, Reason: { } reason } => WaitingFor(step, reason, simulation),
        Standing => "Nothing to do",
        var other => throw new ArgumentException($"Unknown activity {other.GetType().Name}.", nameof(vehicle)),
    };

    public static string Describe(ForecastEntry entry, FarmSimulation simulation) => entry switch
    {
        { Kind: ForecastKind.Work, Step: { } step } => Name(step, simulation),
        { Kind: ForecastKind.Wait, Step: { } step, Reason: { } reason } => WaitingFor(step, reason, simulation),
        { Kind: ForecastKind.Drive } => DrivingFor(entry.Step, simulation),
        _ => throw new ArgumentException($"Unknown entry {entry}.", nameof(entry)),
    };

    /// <summary>When an activity will be over, if that is certain by now.</summary>
    public static long? EndMs(Activity activity) => activity switch
    {
        Working working => working.EndMs,
        Driving driving => driving.EndMs,
        _ => null,
    };

    /// <summary>When the forecast has a step start, or finish if it is under way or isn't field work.</summary>
    public static (string Text, bool IsAlert) StepTime(VehicleStep step, Vehicle vehicle, PlayerOrders orders, FarmSimulation simulation)
    {
        if (!orders.IsForecastCurrent) return ("…", false);
        var entries = orders.Forecast!.Of(vehicle.Id);
        var now = simulation.DateAt(simulation.NowMs);
        string At(long at) => When(simulation.DateAt(at), now);
        long? finishedMs = null;
        foreach (var entry in entries)
        {
            if (entry.Step?.Id != step.Id) continue;
            if (entry is { Kind: ForecastKind.Wait, EndMs: null })
                return (entry.Reason switch
                {
                    WaitReason.FieldNotReady => "Not ready",
                    WaitReason.WrongImplement => "Wrong implement",
                    WaitReason.ImplementInUse => "In use",
                    _ => throw new InvalidOperationException($"Unknown reason {entry.Reason}."),
                }, true);
            if (entry.Kind == ForecastKind.Work)
                return (entry.StartMs > simulation.NowMs ? At(entry.StartMs) : entry.EndMs is { } doneMs ? $"done {At(doneMs)}" : "", false);
            // Driving there, then perhaps waiting: the last of them says when it is done.
            finishedMs = entry.EndMs;
        }
        if (step is not WorkField && finishedMs is { } ms) return (At(ms), false);
        return (entries.Count > 0 && entries[^1].EndMs is null ? "Unknown" : "", false);
    }

    private static string DrivingFor(VehicleStep? step, FarmSimulation simulation) => step switch
    {
        WorkField work => $"Driving to {FieldName(work, simulation)}",
        null => "Driving to the road",
        _ => "Driving to the farmyard",
    };

    private static string WaitingFor(VehicleStep step, WaitReason reason, FarmSimulation simulation) => (step, reason) switch
    {
        (WorkField work, WaitReason.WrongImplement) => $"Needs a {Name(work.Kind).ToLowerInvariant()} implement",
        (WorkField work, _) => $"Waiting for {FieldName(work, simulation)}",
        (AttachImplement attach, _) => $"Waiting for {ImplementName(attach, simulation)}",
        _ => throw new ArgumentException($"Nothing to wait for in {step.GetType().Name}.", nameof(step)),
    };

    private static string ImplementName(AttachImplement attach, FarmSimulation simulation) => simulation.Implement(attach.Implement)!.Implement.Name;

    private static string FieldName(WorkField work, FarmSimulation simulation) => simulation.Field(work.Field)!.Pixels.Field.Name;
}
