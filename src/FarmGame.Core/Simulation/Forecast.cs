using FarmGame.Core.FieldWork;

namespace FarmGame.Core.Simulation;

public enum ForecastKind
{
    Drive,
    Wait,
    Work,
    Empty,
    Support,
    ChangeImplement,
}

/// <summary>Something a vehicle will do. Its work on a job is one entry, from its first strip there until it has finished its last and emptied its tank, if it can.</summary>
/// <param name="Step">The step it is for, or null if its queue is empty by then.</param>
/// <param name="Reason">What it waits for, if it waits.</param>
/// <param name="Warning">What is probably wrong with the work, if it works.</param>
/// <param name="EndMs">Null if it isn't over as far ahead as the forecast looks.</param>
/// <param name="After">How the vehicle is when it is over, or at the end of the forecast.</param>
public sealed record ForecastEntry(ForecastKind Kind, VehicleStep? Step, WaitReason? Reason, WorkWarning? Warning, long StartMs, long? EndMs, ForecastState After)
{
    /// <summary>What interrupts the work, in time order: emptying into a trailer on the field, with the way there and back, waits, and drives to another part of the field. Those that were over before the forecast was made aren't known.</summary>
    public IReadOnlyList<ForecastEntry> Pauses { get; init; } = [];
}

/// <summary>How a vehicle is at some time.</summary>
/// <param name="GrainGrams">In its tank and on its trailers.</param>
public sealed record ForecastState(MountedImplements Mounted, long GrainGrams, VehiclePose Pose);

/// <summary>
/// What the vehicles will do with the queues they have now (07, Forecast). Found by running a copy of the simulation
/// ahead, so it follows the same rules and never changes the game. Until something is random or the weather matters,
/// it is exact. Holds until the next command.
/// </summary>
public sealed class Forecast
{
    private const long StepMs = 86_400_000;

    private readonly Dictionary<VehicleId, List<ForecastEntry>> _entries;

    private readonly Dictionary<VehicleId, ForecastState> _atStart;

    private Forecast(Dictionary<VehicleId, ForecastState> atStart, Dictionary<VehicleId, List<ForecastEntry>> entries, long startMs, long endMs) =>
        (_atStart, _entries, StartMs, EndMs) = (atStart, entries, startMs, endMs);

    /// <summary>When it was made.</summary>
    public long StartMs { get; }

    /// <summary>How far ahead it looked.</summary>
    public long EndMs { get; }

    /// <summary>How the vehicle was when the forecast was made, or null if it came to the farm later.</summary>
    public ForecastState? AtStart(VehicleId vehicle) => _atStart.GetValueOrDefault(vehicle);

    /// <summary>What the vehicle will do, in time order, starting with what it is doing now. Standing without a step isn't listed. Nothing for a vehicle that came to the farm later.</summary>
    public IReadOnlyList<ForecastEntry> Of(VehicleId vehicle) => _entries.GetValueOrDefault(vehicle) ?? (IReadOnlyList<ForecastEntry>)[];

    /// <summary>What the vehicle will do, with each pause listed after the work it interrupts.</summary>
    public IEnumerable<ForecastEntry> WithPauses(VehicleId vehicle) => Of(vehicle).SelectMany(e => e.Pauses.Prepend(e));

    /// <summary>The waits without an end in sight that begin next after a time, all at the same moment. Empty if there are none.</summary>
    public IReadOnlyList<(VehicleId Vehicle, ForecastEntry Wait)> NextEndlessWaits(long afterMs)
    {
        var waits = (from vehicle in _entries
                     from entry in vehicle.Value
                     where entry is { Kind: ForecastKind.Wait, EndMs: null } && entry.StartMs > afterMs
                     orderby entry.StartMs, vehicle.Key.Value
                     select (vehicle.Key, entry)).ToList();
        return waits.TakeWhile(w => w.entry.StartMs == waits[0].entry.StartMs).ToList();
    }

    /// <param name="copy">A copy of the simulation, which is used up.</param>
    public static Forecast Run(FarmSimulation copy, CancellationToken cancellation = default)
    {
        var startMs = copy.NowMs;
        var atStart = copy.Vehicles.ToDictionary(v => v.Id, v => v.StateNow());
        var entries = copy.Vehicles.ToDictionary(v => v.Id, _ => new List<ForecastEntry>());
        var current = copy.Vehicles.ToDictionary(v => v.Id, v => v.Activity);
        var supportedSince = copy.Vehicles.Where(v => v.Activity.Step is SupportJob).ToDictionary(v => (v.Id, v.Activity.Step), v => v.Support.StartMs);
        // Work that has started already is shown from its start, also if the vehicle has stopped just now.
        foreach (var vehicle in copy.Vehicles)
            if (vehicle.FieldWork.StartedMs is { } startedMs && startedMs < vehicle.Activity.StartMs)
                entries[vehicle.Id].Add(new ForecastEntry(ForecastKind.Work, vehicle.Activity.Step, null, vehicle.Activity.Pass?.Warning, startedMs, vehicle.Activity.StartMs, atStart[vehicle.Id]));
        copy.ActivityBegan = vehicle =>
        {
            Finish(vehicle.Id, copy.NowMs);
            current[vehicle.Id] = vehicle.Activity;
        };

        var endMs = copy.NowMs + copy.ForecastMs;
        while (copy.NowMs < endMs && copy.Vehicles.Any(v => v.Activity is not Standing { Step: null }))
        {
            cancellation.ThrowIfCancellationRequested();
            copy.AdvanceTo(Math.Min(endMs, copy.NowMs + StepMs));
        }
        foreach (var vehicle in copy.Vehicles) Finish(vehicle.Id, null);
        return new Forecast(atStart, entries, startMs, endMs);

        void Finish(VehicleId vehicle, long? endedMs)
        {
            var activity = current[vehicle];
            if (activity is Standing { Step: null } || activity.StartMs == endedMs) return;
            var kind = activity switch
            {
                // All of a support job is one entry, unless nothing comes of it.
                Standing { Step: SupportJob, Reason: var waitsFor } when endedMs is null || waitsFor == WaitReason.NoImplement => ForecastKind.Wait,
                { Step: SupportJob } => ForecastKind.Support,
                Driving { ToTrailer: not null } => ForecastKind.Empty,
                // On the way back to a strip that it had to leave for a trailer.
                Driving { Pass: { } pass } when pass.StartMs < activity.StartMs => ForecastKind.Empty,
                Driving => ForecastKind.Drive,
                Working => ForecastKind.Work,
                Emptying => ForecastKind.Empty,
                ChangingImplement => ForecastKind.ChangeImplement,
                Standing or InLine => ForecastKind.Wait,
                _ => throw new InvalidOperationException($"Unknown activity {activity.GetType().Name}."),
            };
            // A wait for a time ends then, even if that is further ahead than the forecast looks.
            endedMs ??= (activity as Standing)?.Step is WaitUntil until ? until.UntilMs : null;
            var reason = kind == ForecastKind.Wait ? (activity as Standing)?.Reason ?? WaitReason.NotItsTurn : (WaitReason?)null;
            // What it has done on a support job before the forecast belongs to the same entry.
            var beganMs = kind == ForecastKind.Support && supportedSince.Remove((vehicle, activity.Step), out var sinceMs) ? sinceMs : activity.StartMs;
            var warning = kind == ForecastKind.Work ? activity.Pass!.Warning : null;
            var entry = new ForecastEntry(kind, activity.Step, reason, warning, beganMs, endedMs, copy.Vehicle(vehicle).StateNow());
            if (entry is { Step: WorkField, Kind: ForecastKind.Work or ForecastKind.Empty }) AddWork(entries[vehicle], entry);
            else Append(entries[vehicle], entry);
        }
    }

    /// <summary>Adds work on a job or emptying for it. Whatever the vehicle has done since it last worked on the same job was a pause.</summary>
    private static void AddWork(List<ForecastEntry> entries, ForecastEntry entry)
    {
        var at = entries.FindLastIndex(e => e.Kind == ForecastKind.Work && e.Step == entry.Step);
        if (at < 0)
        {
            at = entries.Count;
            entries.Add(entry with { Kind = ForecastKind.Work });
        }
        var work = entries[at];
        var since = entries[(at + 1)..];
        if (entry.Kind == ForecastKind.Empty) since.Add(entry);
        if (since.Count > 0)
        {
            var pauses = work.Pauses.ToList();
            foreach (var pause in since) Append(pauses, pause);
            work = work with { Pauses = pauses };
        }
        entries.RemoveRange(at + 1, entries.Count - at - 1);
        entries[at] = work with { Warning = entry.Warning ?? work.Warning, EndMs = entry.EndMs, After = entry.After };
    }

    /// <summary>Adds an entry, or makes the last one longer if it goes on with the same. The way to a field and then to the first strip there are one drive, for example.</summary>
    private static void Append(List<ForecastEntry> entries, ForecastEntry entry)
    {
        if (entry.Kind != ForecastKind.Wait && entries is [.., var last] && last.Kind == entry.Kind && last.Step == entry.Step && last.EndMs == entry.StartMs)
            entries[^1] = last with { EndMs = entry.EndMs, After = entry.After };
        else entries.Add(entry);
    }
}
