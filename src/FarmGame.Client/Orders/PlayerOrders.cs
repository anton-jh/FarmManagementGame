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
    private readonly List<(Vehicle Vehicle, StepId Step)> _unchecked = [];
    private CancellationTokenSource? _cancellation;
    private Task<Forecast>? _forecasting;

    public PlayerOrders(FarmSimulation simulation)
    {
        _simulation = simulation;
        StartForecast();
    }

    /// <summary>Raised after a command, with the reason if it was refused.</summary>
    public event Action<string?>? Given;

    /// <summary>Raised when the forecast shows that work just queued has something wrong with it.</summary>
    public event Action<Vehicle, ForecastEntry>? Warned;

    /// <summary>What the vehicles will do, or null until the first forecast is ready or if it failed.</summary>
    public Forecast? Forecast { get; private set; }

    /// <summary>Whether the forecast belongs to the queues as they are now.</summary>
    public bool IsForecastCurrent => _forecasting is null && Forecast is not null;

    public void Give(Command command)
    {
        var refusal = _simulation.Apply(command);
        if (refusal is null)
        {
            if (command is AddFieldWork work && _simulation.Vehicles.First(v => v.Id == work.Vehicle) is { Steps: [.., var added] } vehicle) _unchecked.Add((vehicle, added.Id));
            StartForecast();
        }
        Given?.Invoke(refusal);
    }

    public override void _Process(double delta)
    {
        if (_forecasting is not { IsCompleted: true } done) return;
        _forecasting = null;
        Forecast = done.IsCompletedSuccessfully ? done.Result : null;
        if (Forecast is null) GD.PushError($"The forecast failed: {done.Exception}");
        else
            foreach (var (vehicle, step) in _unchecked)
                if (Forecast.Of(vehicle.Id).FirstOrDefault(e => e.Step?.Id == step && HudText.Problem(e) is not null) is { } entry) Warned?.Invoke(vehicle, entry);
        _unchecked.Clear();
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
