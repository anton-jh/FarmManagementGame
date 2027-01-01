using FarmGame.Client.Orders;
using FarmGame.Client.Time;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>A line at the top of the view: why the last command was refused, what is wrong with a step just queued, that a job has nobody left, that copied work has a long wait, or what vehicles have run into. That last one stays while the game is paused.</summary>
public sealed partial class Notice : PanelContainer
{
    private const double AlertSeconds = 4;

    private const int MostAlerts = 4;

    private readonly FarmSimulation _simulation;
    private readonly Label _text = new();
    private readonly GameClock _clock;
    private readonly List<(string Text, double SecondsLeft, bool StaysInPause)> _alerts = [];

    /// <summary>How many of the simulation's alerts were shown or are older than the game's window.</summary>
    private int _seenAlerts;

    public Notice(FarmSimulation simulation, PlayerOrders orders, GameClock clock)
    {
        (_simulation, _clock) = (simulation, clock);
        _seenAlerts = simulation.Alerts.Count;
        MouseFilter = MouseFilterEnum.Ignore;
        _text.AddThemeColorOverride("font_color", HudTheme.Alert);
        AddChild(_text);
        orders.Given += ShowRefusal;
        orders.Warned += (vehicle, entry) =>
        {
            if (!IsKnown(vehicle, entry)) Alert($"{vehicle.Name}, {HudText.Name(entry.Step!, simulation)}: {HudText.Problem(entry)}");
        };
        orders.WaitsLong += (vehicle, entry) => Alert($"{vehicle.Name}, {HudText.Duration(entry.EndMs!.Value - entry.StartMs)}: {HudText.Describe(entry, simulation)}");
        orders.JobAbandoned += job => Alert($"{job.Field.Pixels.Field.Name}: nobody is left on job {HudText.JobNumber(job)}");
        clock.SkipEnded += ShowSkipEnd;
        ShowNow();
    }

    /// <summary>Whether an alert has said already that the vehicle needs the player for this.</summary>
    private bool IsKnown(Vehicle vehicle, ForecastEntry entry) =>
        _simulation.Alerts.Any(a => a.Vehicle == vehicle.Id && a.Wait is { } wait && wait.Step?.Id == entry.Step?.Id && wait.Reason == entry.Reason && wait.StartMs == entry.StartMs);

    /// <summary>Its alerts are shown like all others.</summary>
    private void ShowSkipEnd(SkipEnd end)
    {
        foreach (var (vehicle, wait) in end.EndlessWaits) Alert($"{HudText.VehicleName(vehicle, _simulation)}: {HudText.Describe(wait, _simulation)}, and no end in sight", staysInPause: true);
        if (end.HasFailed) Alert("Can't skip: the forecast failed", staysInPause: true);
    }

    /// <summary>What was wrong before a command is over once it is given. What vehicles have run into may not be.</summary>
    private void ShowRefusal(string? refusal)
    {
        _alerts.RemoveAll(a => !a.StaysInPause);
        if (refusal is null) ShowNow();
        else Alert(refusal);
    }

    private void Alert(string text, bool staysInPause = false)
    {
        if (_alerts.Count == MostAlerts) _alerts.RemoveAt(0);
        _alerts.Add((text, AlertSeconds, staysInPause));
        ShowNow();
    }

    public override void _Process(double delta)
    {
        for (; _seenAlerts < _simulation.Alerts.Count; _seenAlerts++) Alert(HudText.Describe(_simulation.Alerts[_seenAlerts], _simulation), staysInPause: true);
        if (_alerts.Count == 0) return;
        for (var i = 0; i < _alerts.Count; i++)
            if (!_alerts[i].StaysInPause || _clock.CurrentSpeed > 0) _alerts[i] = _alerts[i] with { SecondsLeft = _alerts[i].SecondsLeft - delta };
        if (_alerts.RemoveAll(a => a.SecondsLeft <= 0) > 0) ShowNow();
    }

    private void ShowNow()
    {
        Visible = _alerts.Count > 0;
        _text.Text = string.Join('\n', _alerts.Select(a => a.Text));
    }
}
