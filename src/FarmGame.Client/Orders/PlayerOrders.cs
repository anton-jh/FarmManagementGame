using FarmGame.Client.Hud;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Orders;

/// <summary>
/// Gives the player's commands to the simulation and keeps the forecast that belongs to them. The forecast is made in
/// the background; until it is ready, the one from before the last command stays.
/// </summary>
public sealed partial class PlayerOrders : Node
{
    private readonly FarmSimulation _simulation;

    /// <summary>New steps that the next forecast is to say something about.</summary>
    private readonly List<(Vehicle Vehicle, StepId Step, bool IsCopied)> _unchecked = [];

    private bool _hasNewObstacle;
    private CancellationTokenSource? _cancellation;
    private Task<Forecast>? _forecasting;

    public PlayerOrders(FarmSimulation simulation)
    {
        _simulation = simulation;
        StartForecast();
    }

    /// <summary>Raised after a command or several that belong together, with the reason if it was refused.</summary>
    public event Action<string?>? Given;

    /// <summary>Raised when a command has left a job with ground to work and nobody to work it.</summary>
    public event Action<FieldJob>? JobAbandoned;

    /// <summary>Raised when the forecast shows that something is wrong with work or a wait just queued, or that something will stand in the way of work for good.</summary>
    public event Action<Vehicle, ForecastEntry>? Warned;

    /// <summary>Raised with the longest wait in work just copied to another field, if it is long enough to matter.</summary>
    public event Action<Vehicle, ForecastEntry>? WaitsLong;

    /// <summary>What the vehicles will do, or null until the first forecast is ready or if it failed.</summary>
    public Forecast? Forecast { get; private set; }

    /// <summary>Whether the forecast belongs to the queues as they are now.</summary>
    public bool IsForecastCurrent => _forecasting is null && Forecast is not null;

    /// <summary>Whether a forecast is being made.</summary>
    public bool IsForecasting => _forecasting is not null;

    /// <summary>Looks as far ahead again from now on, with the same queues.</summary>
    public void RenewForecast() => StartForecast();

    /// <inheritdoc cref="Give(IReadOnlyList{Command})"/>
    public bool Give(Command command) => Give([command]);

    /// <summary>Gives commands that belong together. If one is refused, those after it aren't given.</summary>
    /// <returns>Whether all were accepted.</returns>
    public bool Give(IReadOnlyList<Command> commands)
    {
        var abandonedBefore = _simulation.AbandonedJobs().ToList();
        string? refusal = null;
        var isAnyApplied = false;
        foreach (var command in commands)
        {
            var lastBefore = _simulation.LastStep;
            refusal = _simulation.Apply(command);
            if (refusal is not null) break;
            isAnyApplied = true;
            var steps = StepsOf(command);
            foreach (var vehicle in _simulation.Vehicles)
            foreach (var step in vehicle.Steps)
                if (step.Id.Value > lastBefore.Value && (command is GiveStep || step is WorkField or WaitForJob or WaitForTrailer or SupportJob)) _unchecked.Add((vehicle, step.Id, command is CopyJobs));
            _hasNewObstacle |= steps.Any(s => s is AddDriveToSpot or AddLeaveImplement or AddDetachInPlace or TakeImplement);
        }
        if (isAnyApplied) StartForecast();
        Given?.Invoke(refusal);
        foreach (var job in _simulation.AbandonedJobs().Except(abandonedBefore)) JobAbandoned?.Invoke(job);
        return refusal is null;
    }

    /// <summary>What a command adds to a queue, one by one.</summary>
    public static IReadOnlyList<StepCommand> StepsOf(Command command) => command switch
    {
        AddSteps several => several.Steps,
        StepCommand one => [one],
        _ => [],
    };

    public override void _Process(double delta)
    {
        if (_forecasting is not { IsCompleted: true } done) return;
        _forecasting = null;
        Forecast = done.IsCompletedSuccessfully ? done.Result : null;
        if (Forecast is null) GD.PushError($"The forecast failed: {done.Exception}");
        else
        {
            foreach (var (vehicle, step, _) in _unchecked) WarnOfFirst(vehicle, Forecast, e => e.Step?.Id == step && HudText.Problem(e) is not null);
            // What is to stand on a field can stop anybody who works there.
            if (_hasNewObstacle)
                foreach (var vehicle in _simulation.Vehicles) WarnOfFirst(vehicle, Forecast, e => e is { Reason: WaitReason.Blocked, EndMs: null });
            TellOfLongestWait(Forecast);
        }
        _unchecked.Clear();
        _hasNewObstacle = false;
    }

    private void WarnOfFirst(Vehicle vehicle, Forecast forecast, Func<ForecastEntry, bool> isWrong)
    {
        if (forecast.WithPauses(vehicle.Id).FirstOrDefault(isWrong) is { } entry) Warned?.Invoke(vehicle, entry);
    }

    /// <summary>In the work just copied. Waits without an end are problems of their own.</summary>
    private void TellOfLongestWait(Forecast forecast)
    {
        var waits = from copied in _unchecked
                    where copied.IsCopied
                    from entry in forecast.WithPauses(copied.Vehicle.Id)
                    where entry.Step?.Id == copied.Step && entry is { Kind: ForecastKind.Wait, EndMs: not null }
                    select (copied.Vehicle, Entry: entry, LengthMs: entry.EndMs!.Value - entry.StartMs);
        if (waits.ToList() is { Count: > 0 } all && all.MaxBy(w => w.LengthMs) is var longest && longest.LengthMs >= _simulation.LongWaitMs) WaitsLong?.Invoke(longest.Vehicle, longest.Entry);
    }

    public override void _ExitTree() => _cancellation?.Cancel();

    private void StartForecast()
    {
        _cancellation?.Cancel();
        _cancellation = new CancellationTokenSource();
        var cancellation = _cancellation.Token;
        // The copy is made here, while nothing else changes the simulation.
        var copy = _simulation.Copy();
        _forecasting = Task.Run(() => Forecast.Run(copy, cancellation), cancellation);
    }
}
