using System.Globalization;
using FarmGame.Client.Orders;
using FarmGame.Client.Overlays;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Saves;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Hud;

/// <summary>How the interface words times, speeds and names.</summary>
public static class HudText
{
    private static readonly CultureInfo English = CultureInfo.InvariantCulture;

    public static string DateTime(DateTime time) => time.ToString("ddd d MMM, HH:mm", English);

    /// <summary>With the year, for dates that can be from another one.</summary>
    public static string LongDate(DateTime time) => time.ToString("d MMM yyyy", English);

    /// <summary>What a save is of, and when it was saved in the player's own time.</summary>
    public static string Describe(SaveInfo save) => $"{save.MapName}, {LongDate(save.FarmDate)}. Saved {LongDate(save.SavedAt.ToLocalTime())}, {Time(save.SavedAt.ToLocalTime())}";

    public static string Count(int count, string what) => count == 1 ? $"1 {what}" : $"{count} {what}s";

    public static string Kilometres(double metres) => string.Create(English, $"{metres / 1000:0.0} km");

    public static string Date(DateTime time) => time.ToString("ddd d MMM", English);

    public static string Time(DateTime time) => time.ToString("HH:mm", English);

    /// <summary>How long something takes, in hours and minutes.</summary>
    public static string Duration(long ms)
    {
        var (hours, minutes) = Math.DivRem(ms / 60_000, 60);
        return hours == 0 ? $"{minutes} min" : minutes == 0 ? $"{hours} h" : $"{hours} h {minutes} min";
    }

    /// <summary>How long something takes, in days and hours if it is a day or more.</summary>
    public static string LongDuration(long ms)
    {
        var (days, hours) = Math.DivRem(ms / 3_600_000, 24);
        return days == 0 ? Duration(ms) : hours == 0 ? Count((int)days, "day") : $"{Count((int)days, "day")} {hours} h";
    }

    /// <summary>The time alone when it is on the same day as now, otherwise with its date.</summary>
    public static string When(DateTime time, DateTime now) => time.Date == now.Date ? Time(time) : DateTime(time);

    public static string Percent(double share) => string.Create(English, $"{Math.Floor(share * 100):0} %");

    public static string Hectares(double hectares) => string.Create(English, $"{hectares:0.0} ha");

    public static string Tonnes(long grams) => string.Create(English, $"{grams / 1e6:0.0} t");

    public static string CubicMetres(double litres) => string.Create(English, $"{litres / 1000:0.0} m³");

    /// <summary>How much there is in a tank or on a trailer.</summary>
    public static void AddGrain(InfoRows rows, string name, GrainContainer container, FarmSimulation simulation) =>
        rows.Add(name, $"{Tonnes(container.Grams)} of {Tonnes(container.CapacityGrams!.Value)}, {CubicMetres(simulation.Grain.Litres(container.Grams))}");

    public static string Metres(double metres) => string.Create(English, $"{metres:0.#} m");

    public static string KmPerHour(double speed) => string.Create(English, $"{speed:0.#} km/h");

    public static string Speed(int speed) => speed switch
    {
        0 => "Pause",
        < 60 => $"{speed}×",
        _ => $"{speed / 60} min/s",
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
        ImplementKind.Trailer => "Trailer",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static string Name(MountPoint point) => point switch
    {
        MountPoint.Header => "Header mount",
        MountPoint.FrontThreePoint => "Front three-point",
        MountPoint.RearThreePoint => "Rear three-point",
        MountPoint.Hitch => "Hitch",
        _ => throw new ArgumentOutOfRangeException(nameof(point), point, null),
    };

    public static string Name(MountPlace place, FarmSimulation simulation) =>
        place.Carrier is { } carrier ? $"On {simulation.Implement(carrier)!.Implement.Name}" : Name(place.Point);

    public static string Names(IEnumerable<MountedImplement> implements) => string.Join(" + ", implements.Select(i => i.Implement.Name));

    /// <summary>A job by the vehicles that are to do it.</summary>
    public static string JobName(FieldJob job, FarmSimulation simulation)
    {
        var vehicles = VehiclesOn(job, simulation);
        return $"job {JobNumber(job)} ({(vehicles.Count == 0 ? "nobody" : string.Join(", ", vehicles))})";
    }

    /// <summary>The names of the vehicles that have work on a job in their queues.</summary>
    public static IReadOnlyList<string> VehiclesOn(FieldJob job, FarmSimulation simulation) =>
        simulation.Vehicles.Where(v => v.Steps.Any(s => s is WorkField work && work.Job == job.Id)).Select(v => v.Name).ToList();

    public static string Name(JobRole role, FieldJob job, FarmSimulation simulation) => role switch
    {
        JobRole.Work => $"Join {JobName(job, simulation)}",
        JobRole.Support => $"Support {JobName(job, simulation)}",
        JobRole.WaitFor => $"Wait for {JobName(job, simulation)}",
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, null),
    };

    /// <summary>A job's place in its field's order, counted from 1.</summary>
    public static int JobNumber(FieldJob job)
    {
        var place = 1;
        while (job.Field.Jobs[place - 1] != job) place++;
        return place;
    }

    /// <summary>How far a job is.</summary>
    public static string JobProgress(FieldJob job, bool isAbandoned, FarmSimulation simulation)
    {
        var share = Percent(job.WorkedShareAt(simulation.NowMs));
        return isAbandoned ? $"Nobody on it, {share}" : share;
    }

    /// <summary>A step in a vehicle's queue, with the implements it will be done with as the queue is now.</summary>
    public static string Name(Vehicle vehicle, int place, FarmSimulation simulation)
    {
        if (vehicle.Steps[place] is not WorkField work) return Name(vehicle.Steps[place], simulation);
        var implements = vehicle.WorkingIn(place);
        return $"{FieldName(work, simulation)}: {(implements.Count == 0 ? "no implement" : string.Join(" + ", implements.Select(i => i.Name)))}";
    }

    public static string Name(VehicleStep step, FarmSimulation simulation) => step switch
    {
        WorkField work => FieldName(work, simulation),
        AttachImplement attach => $"Attach {ImplementName(attach.Implement, simulation)}",
        DetachImplement detach => $"Detach {ImplementName(detach.Implement, simulation)}",
        DetachInPlace detach => $"Detach {ImplementName(detach.Implement, simulation)} on the spot",
        DriveToFarmyard => "Drive to farmyard",
        EmptyAtFarmyard => "Empty at farmyard",
        LeaveImplement leave => $"Leave {ImplementName(leave.Implement, simulation)} on {FieldName(leave.Field, simulation)}",
        DriveToSpot drive => $"Drive to a spot on {FieldName(drive.Field, simulation)}",
        WaitForTrailer wait => $"Wait for a full trailer on {FieldName(wait.Field, simulation)}",
        SupportJob support => $"Support {JobPlace(support.Field, support.Job, simulation)}",
        WaitUntil wait => $"Wait until {Until(wait, simulation)}",
        WaitForJob wait => $"Wait for {JobPlace(wait.Field, wait.Job, simulation)}",
        _ => throw new ArgumentException($"Unknown step {step.GetType().Name}.", nameof(step)),
    };

    /// <summary>What a vehicle is doing now, in a few words.</summary>
    public static string Doing(Vehicle vehicle, FarmSimulation simulation) => vehicle.Activity switch
    {
        Working { Step: WorkField work } => $"Working {FieldName(work, simulation)}",
        Driving { ToTrailer: { } trailer } => $"Driving to {ImplementName(trailer, simulation)}",
        Driving { Step: SupportJob } when vehicle.Meets is { } combine => $"Driving to {simulation.Vehicles.First(v => v.Id == combine).Name}",
        Driving { Step: SupportJob support } when !vehicle.IsHauling => $"Driving to {FieldName(support.Field, simulation)}",
        Driving { Step: var step } => DrivingFor(step, simulation),
        Emptying { Into: { } trailer } => $"Emptying into {ImplementName(trailer, simulation)}",
        Emptying => "Emptying at the farmyard",
        InLine => "Waiting to unload",
        ChangingImplement { Step: { } step } => Changing(step, simulation),
        Standing { Step: WorkField, Reason: WaitReason.TankFull } => "Stopped, tank full",
        Standing { Step: WorkField, Reason: WaitReason.Blocked } => "Stopped, something in the way",
        Standing { Step: WorkField, Reason: WaitReason.TrailerComing } => "Waiting for a trailer",
        Standing { Step: WorkField work, Pass: not null } => $"Waiting for ground on {FieldName(work, simulation)}",
        Standing { Step: { } step, Reason: { } reason } => WaitingFor(step, reason, simulation),
        Standing => "Idle",
        var other => throw new ArgumentException($"Unknown activity {other.GetType().Name}.", nameof(vehicle)),
    };

    /// <summary>How far a vehicle is with a step, in a word or two.</summary>
    public static string Progress(VehicleStep step, Vehicle vehicle) => vehicle.Activity.Step != step ? "queued" : vehicle.Activity switch
    {
        Working => "working",
        Driving { ToTrailer: not null } or Emptying => "emptying",
        Driving => "on its way",
        ChangingImplement => step is AttachImplement ? "attaching" : "detaching",
        Standing { Reason: WaitReason.TankFull } => "tank full",
        Standing { Reason: WaitReason.Blocked } => "blocked",
        Standing { Reason: WaitReason.Collecting } => "collecting",
        Standing or InLine => "waiting",
        var other => throw new ArgumentException($"Unknown activity {other.GetType().Name}.", nameof(vehicle)),
    };

    public static string Describe(ForecastEntry entry, FarmSimulation simulation) => entry switch
    {
        { Kind: ForecastKind.Work, Step: { } step } => Problem(entry) is { } problem ? $"{Name(step, simulation)}: {problem}" : Name(step, simulation),
        { Kind: ForecastKind.Wait, Step: { } step, Reason: { } reason } => WaitingFor(step, reason, simulation),
        { Kind: ForecastKind.Empty, Step: WorkField work } => $"Emptying into a trailer on {FieldName(work, simulation)}",
        { Kind: ForecastKind.Empty } => "Emptying at the farmyard",
        { Kind: ForecastKind.ChangeImplement, Step: { } step } => Changing(step, simulation),
        { Kind: ForecastKind.Support, Step: SupportJob support } => $"Supporting {FieldName(support.Field, simulation)}",
        { Kind: ForecastKind.Drive } => DrivingFor(entry.Step, simulation),
        _ => throw new ArgumentException($"Unknown entry {entry}.", nameof(entry)),
    };

    /// <summary>What the player should look at in a forecast entry, or null if nothing is wrong.</summary>
    public static string? Problem(ForecastEntry entry) => entry switch
    {
        { Warning: { } warning } => warning switch
        {
            WorkWarning.DestroysCrop => "Destroys the crop",
            WorkWarning.DestroysSeed => "Destroys the seed",
            WorkWarning.ChangesNothing => "Changes nothing",
            _ => throw new ArgumentOutOfRangeException(nameof(entry), warning, null),
        },
        _ => Problem(entry.Step, entry.Reason, neverEnds: entry.EndMs is null),
    };

    /// <summary>What the player should do something about when a vehicle waits, or null if it only has to wait.</summary>
    private static string? Problem(VehicleStep? step, WaitReason? reason, bool neverEnds) => reason switch
    {
        WaitReason.NoImplement when step is SupportJob => "No trailer",
        WaitReason.NoImplement => "No implement",
        WaitReason.ImplementsChanged => "Planned with other implements",
        WaitReason.OnRoad => "Can't detach on a road",
        WaitReason.NoMountingPoint => "Nowhere to attach it",
        WaitReason.MountingPointTaken => "Mounting point taken",
        WaitReason.TankFull => "Tank full",
        WaitReason.Blocked when neverEnds => "Blocked",
        WaitReason.GroundNotReady => "Field isn't ready",
        WaitReason.ImplementInUse when neverEnds => "Implement in use",
        WaitReason.OtherWorkFirst when neverEnds => "Job before isn't done",
        WaitReason.TrailerComing when neverEnds => "No trailer comes",
        WaitReason.JobNotDone or WaitReason.TrailerNotFull or WaitReason.NothingToCollect or WaitReason.Collecting when neverEnds => "Never ends",
        _ => null,
    };

    /// <summary>Whether a vehicle stands still and won't go on unless the player does something about it, as far as is known.</summary>
    public static bool IsStuck(Vehicle vehicle, PlayerOrders orders)
    {
        if (vehicle.Activity is not Standing { Reason: { } reason, Step: var step }) return false;
        var wait = orders.IsForecastCurrent ? orders.Forecast!.WithPauses(vehicle.Id).FirstOrDefault(e => e.Kind == ForecastKind.Wait && e.Step?.Id == step?.Id && e.Reason == reason) : null;
        return Problem(step, reason, neverEnds: wait is { EndMs: null }) is not null;
    }

    /// <summary>What the simulation wants the player to know.</summary>
    public static string Describe(Alert alert, FarmSimulation simulation)
    {
        var name = VehicleName(alert.Vehicle, simulation);
        var where = alert.Field is { } field ? $"{name}, {FieldName(field, simulation)}" : name;
        return alert.Kind switch
        {
            AlertKind.Blocked => $"{where}: something is in the way",
            AlertKind.TankFull => $"{where}: tank full, stopped",
            AlertKind.LeftWithGrain => $"{where}: left with {Tonnes(alert.GrainGrams)} in the tank",
            AlertKind.NeedsPlayer when alert.Wait is { Step: { } step, Reason: { } reason } => $"{where}: {WaitingFor(step, reason, simulation)}",
            _ => throw new ArgumentOutOfRangeException(nameof(alert), alert.Kind, null),
        };
    }

    /// <summary>What <see cref="EndMs"/> is called.</summary>
    public static string EndName(Vehicle vehicle) => vehicle.Activity is Driving ? "Arrives" : "Done";

    /// <summary>The vehicle that has an implement, or the field or farmyard it is on.</summary>
    public static string PlaceOf(FarmImplement implement, FarmSimulation simulation) =>
        simulation.HolderOf(implement.Implement.Id) is { } holder ? holder.Name
        : implement.LeftAt is { } spot ? simulation.Field(spot.Field)!.Pixels.Field.Name
        : simulation.FarmyardOf(implement)!.Farmyard.Name;

    /// <summary>When a vehicle has arrived, or is done with the work it does now as things stand. Null if that isn't known.</summary>
    public static long? EndMs(Vehicle vehicle, PlayerOrders orders)
    {
        if (vehicle.Activity is Driving driving) return driving.EndMs;
        if (vehicle.Activity is Emptying emptying) return emptying.Transfer.EndMs;
        if (vehicle.Activity is ChangingImplement change) return change.EndMs;
        if (vehicle.Activity is not { Pass: not null, Step: var step } || !orders.IsForecastCurrent) return null;
        var entries = orders.Forecast!.Of(vehicle.Id);
        return EndlessStop(entries, step!) is null ? entries.LastOrDefault(e => e.Kind == ForecastKind.Work && e.Step == step)?.EndMs : null;
    }

    /// <summary>When the forecast has a step start, or finish if it is under way or isn't field work.</summary>
    public static (string Text, bool IsAlert) StepTime(VehicleStep step, Vehicle vehicle, PlayerOrders orders, FarmSimulation simulation)
    {
        // Its name says when already.
        if (step is WaitUntil) return ("", false);
        if (!orders.IsForecastCurrent) return ("…", false);
        var entries = orders.Forecast!.Of(vehicle.Id);
        var now = simulation.DateAt(simulation.NowMs);
        string At(long at) => When(simulation.DateAt(at), now);
        string? problem = null;
        long? finishedMs = null;
        foreach (var entry in entries)
        {
            if (entry.Step?.Id != step.Id) continue;
            problem = Problem(entry) ?? entry.Pauses.Where(p => !(p.EndMs <= simulation.NowMs)).Select(Problem).FirstOrDefault(p => p is not null) ?? problem;
            if (entry is { Kind: ForecastKind.Wait, EndMs: null }) return (problem ?? "Unknown", true);
            if (entry.Kind == ForecastKind.Work && EndlessStop(entries, step) is { } stop)
            {
                problem = Problem(stop);
                return With(At(stop.StartMs));
            }
            if (entry.Kind == ForecastKind.Work)
                return With(entry.StartMs > simulation.NowMs ? At(entry.StartMs) : entry.EndMs is { } doneMs ? $"done {At(doneMs)}{(vehicle.Tank is not null && entry.After.GrainGrams > 0 ? $", {Tonnes(entry.After.GrainGrams)} in tank" : "")}" : "");
            // Driving there, then perhaps waiting: the last of them says when it is done.
            finishedMs = entry.EndMs;
        }
        if (step is not WorkField && finishedMs is { } ms) return With(At(ms));
        return With(entries.Count > 0 && entries[^1].EndMs is null ? "Unknown" : "");

        (string, bool) With(string time) => problem is null ? (time, false) : (time.Length == 0 ? problem : $"{problem}, {time}", true);
    }

    /// <summary>Where a step comes to a stop that the forecast never sees ending, if it does.</summary>
    private static ForecastEntry? EndlessStop(IReadOnlyList<ForecastEntry> entries, VehicleStep step) =>
        entries.FirstOrDefault(e => e.Step?.Id == step.Id && e is { Kind: ForecastKind.Wait, EndMs: null });

    private static string DrivingFor(VehicleStep? step, FarmSimulation simulation) => step switch
    {
        WorkField work => $"Driving to {FieldName(work, simulation)}",
        LeaveImplement leave => $"Driving to {FieldName(leave.Field, simulation)}",
        DriveToSpot drive => $"Driving to {FieldName(drive.Field, simulation)}",
        AttachImplement attach => $"Driving to {ImplementName(attach.Implement, simulation)}",
        WaitUntil or WaitForJob or WaitForTrailer or null => "Driving to the road",
        _ => "Driving to the farmyard",
    };

    private static string Changing(VehicleStep step, FarmSimulation simulation) => step switch
    {
        AttachImplement attach => $"Attaching {ImplementName(attach.Implement, simulation)}",
        DetachImplement detach => $"Detaching {ImplementName(detach.Implement, simulation)}",
        DetachInPlace detach => $"Detaching {ImplementName(detach.Implement, simulation)}",
        LeaveImplement leave => $"Detaching {ImplementName(leave.Implement, simulation)}",
        _ => throw new ArgumentException($"{step.GetType().Name} doesn't change implements.", nameof(step)),
    };

    private static string WaitingFor(VehicleStep step, WaitReason reason, FarmSimulation simulation) => (step, reason) switch
    {
        (_, WaitReason.NotItsTurn) => "Waiting to unload",
        (WorkField work, WaitReason.TankFull) => $"Tank full on {FieldName(work, simulation)}",
        (WorkField work, WaitReason.Blocked) => $"Something in the way on {FieldName(work, simulation)}",
        (WorkField work, WaitReason.TrailerComing) => $"Waiting for a trailer on {FieldName(work, simulation)}",
        (WorkField work, WaitReason.NoImplement) => $"No implement for {FieldName(work, simulation)}",
        (WorkField work, WaitReason.ImplementsChanged) => $"{FieldName(work, simulation)} was planned with other implements",
        (WorkField work, _) => $"Waiting for {FieldName(work, simulation)}",
        (AttachImplement attach, WaitReason.NoMountingPoint) => $"Nowhere to attach {ImplementName(attach.Implement, simulation)}",
        (AttachImplement attach, WaitReason.MountingPointTaken) => $"No free mounting point for {ImplementName(attach.Implement, simulation)}",
        (AttachImplement attach, _) => $"Waiting for {ImplementName(attach.Implement, simulation)}",
        (DetachInPlace detach, _) => $"Can't detach {ImplementName(detach.Implement, simulation)} on a road",
        (WaitUntil wait, _) => $"Waiting until {Until(wait, simulation)}",
        (WaitForTrailer wait, _) => $"Waiting for a full trailer on {FieldName(wait.Field, simulation)}",
        (WaitForJob wait, _) => $"Waiting for {JobPlace(wait.Field, wait.Job, simulation)}",
        (SupportJob support, WaitReason.NoImplement) => $"No trailer for {FieldName(support.Field, simulation)}",
        (SupportJob support, WaitReason.Collecting) => $"Collecting grain on {FieldName(support.Field, simulation)}",
        (SupportJob support, _) => $"Waiting for grain on {FieldName(support.Field, simulation)}",
        _ => throw new ArgumentException($"Nothing to wait for in {step.GetType().Name}.", nameof(step)),
    };

    public static string VehicleName(VehicleId vehicle, FarmSimulation simulation) => simulation.Vehicles.First(v => v.Id == vehicle).Name;

    private static string ImplementName(ImplementId implement, FarmSimulation simulation) => simulation.Implement(implement)!.Implement.Name;

    private static string FieldName(WorkField work, FarmSimulation simulation) => FieldName(work.Field, simulation);

    private static string FieldName(FieldId field, FarmSimulation simulation) => simulation.Field(field)!.Pixels.Field.Name;

    private static string Until(WaitUntil wait, FarmSimulation simulation) => When(simulation.DateAt(wait.UntilMs), simulation.DateAt(simulation.NowMs));

    /// <summary>A job that a step is about, by its field and place there. It can be done already.</summary>
    private static string JobPlace(FieldId field, JobId id, FarmSimulation simulation) =>
        simulation.Field(field)!.Job(id) is { } job ? $"job {JobNumber(job)}, {FieldName(field, simulation)}" : FieldName(field, simulation);
}
