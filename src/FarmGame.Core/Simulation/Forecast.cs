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

/// <summary>Something a vehicle will do. Emptying into trailers on the field is part of the work, and so are stops between two strips of a job that follows another, unless the forecast doesn't see them end.</summary>
/// <param name="Step">The step it is for, or null if its queue is empty by then.</param>
/// <param name="Reason">What it waits for, if it waits.</param>
/// <param name="Warning">What is probably wrong with the work, if it works.</param>
/// <param name="EndMs">Null if it isn't over as far ahead as the forecast looks.</param>
/// <param name="After">How the vehicle is when it is over, or at the end of the forecast.</param>
public sealed record ForecastEntry(ForecastKind Kind, VehicleStep? Step, WaitReason? Reason, WorkWarning? Warning, long StartMs, long? EndMs, ForecastState After);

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
                // On the way back to a strip that it had to leave, the work has already started.
                Driving { ToTrailer: not null } or Emptying { Into: not null } => ForecastKind.Work,
                Driving { Pass: { } pass } when pass.StartMs < activity.StartMs => ForecastKind.Work,
                Driving => ForecastKind.Drive,
                Working => ForecastKind.Work,
                Emptying => ForecastKind.Empty,
                ChangingImplement => ForecastKind.ChangeImplement,
                Standing { Pass: not null, Reason: WaitReason.OtherWorkFirst } when endedMs is not null => ForecastKind.Work,
                Standing or InLine => ForecastKind.Wait,
                _ => throw new InvalidOperationException($"Unknown activity {activity.GetType().Name}."),
            };
            // A wait for a time ends then, even if that is further ahead than the forecast looks.
            endedMs ??= (activity as Standing)?.Step is WaitUntil until ? until.UntilMs : null;
            var work = kind == ForecastKind.Work ? activity.Pass : null;
            var after = copy.Vehicle(vehicle).StateNow();
            // The way to a field and then to the first strip there are one drive, and the work before and after a stop is one.
            if (kind != ForecastKind.Wait && entries[vehicle] is [.., var last] && last.Kind == kind && last.Step == activity.Step)
            {
                entries[vehicle][^1] = last with { Warning = work?.Warning ?? last.Warning, EndMs = endedMs, After = after };
                return;
            }
            var reason = kind == ForecastKind.Wait ? (activity as Standing)?.Reason ?? WaitReason.NotItsTurn : (WaitReason?)null;
            var beganMs = work?.WorkingSinceMs ?? activity.StartMs;
            // What it has done on a support job before the forecast belongs to the same entry.
            if (kind == ForecastKind.Support && supportedSince.Remove((vehicle, activity.Step), out var sinceMs)) beganMs = sinceMs;
            entries[vehicle].Add(new ForecastEntry(kind, activity.Step, reason, work?.Warning, beganMs, endedMs, after));
        }
    }
}
