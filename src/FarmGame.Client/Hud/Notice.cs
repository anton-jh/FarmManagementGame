using FarmGame.Client.Orders;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>A line at the top of the view: what a click does while picking fields, why the last command was refused, what is wrong with a step just queued, that a job has nobody left, or what vehicles have run into.</summary>
public sealed partial class Notice : PanelContainer
{
    private const double AlertSeconds = 4;

    private const int MostAlerts = 4;

    private readonly FarmSimulation _simulation;
    private readonly FieldPicking _picking;
    private readonly Label _text = new();
    private readonly List<(string Text, double SecondsLeft)> _alerts = [];

    /// <summary>How many of the simulation's alerts were shown or are older than the game's window.</summary>
    private int _seenAlerts;

    public Notice(FarmSimulation simulation, PlayerOrders orders, FieldPicking picking)
    {
        _simulation = simulation;
        _picking = picking;
        _seenAlerts = simulation.Alerts.Count;
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_text);
        picking.Changed += ShowNow;
        orders.Given += ShowRefusal;
        orders.Warned += (vehicle, entry) => Alert($"{vehicle.Name}, {HudText.Name(entry.Step!, simulation)}: {HudText.Problem(entry)}");
        orders.JobAbandoned += job => Alert($"{job.Field.Pixels.Field.Name}: nobody is left on job {HudText.JobNumber(job)}");
        picking.Refused += Alert;
        ShowNow();
    }

    /// <summary>What was wrong before a command is over once it is given.</summary>
    private void ShowRefusal(string? refusal)
    {
        _alerts.Clear();
        if (refusal is null) ShowNow();
        else Alert(refusal);
    }

    private void Alert(string text)
    {
        if (_alerts.Count == MostAlerts) _alerts.RemoveAt(0);
        _alerts.Add((text, AlertSeconds));
        ShowNow();
    }

    public override void _Process(double delta)
    {
        for (; _seenAlerts < _simulation.Alerts.Count; _seenAlerts++) Alert(HudText.Describe(_simulation.Alerts[_seenAlerts], _simulation));
        if (_alerts.Count == 0) return;
        for (var i = 0; i < _alerts.Count; i++) _alerts[i] = _alerts[i] with { SecondsLeft = _alerts[i].SecondsLeft - delta };
        if (_alerts.RemoveAll(a => a.SecondsLeft <= 0) > 0) ShowNow();
    }

    private void ShowNow()
    {
        var text = _alerts.Count > 0 ? string.Join('\n', _alerts.Select(a => a.Text)) : _picking.Current is not var (vehicle, purpose) ? null : purpose switch
        {
            PickPurpose.Work => $"{vehicle.Name}: click fields to add. Esc to finish.",
            PickPurpose.Wait => $"{vehicle.Name}: click the field with the job to wait for. Esc to cancel.",
            PickPurpose.Support => $"{vehicle.Name}: click the field with the harvest to support. Esc to cancel.",
            PickPurpose.Drive => $"{vehicle.Name}: click where on a field to drive. Esc to cancel.",
            PickPurpose.Leave leave => $"{vehicle.Name}: click where on a field to leave {_simulation.Implement(leave.Implement)!.Implement.Name}. Esc to cancel.",
            _ => throw new InvalidOperationException($"Unknown purpose {purpose}."),
        };
        Visible = text is not null;
        _text.Text = text ?? "";
        _text.AddThemeColorOverride("font_color", _alerts.Count == 0 ? HudTheme.Text : HudTheme.Alert);
    }
}
