using FarmGame.Client.Orders;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>A line at the top of the view: what a click does while picking fields, why the last command was refused, what is wrong with a step just queued, or that a job has nobody left.</summary>
public sealed partial class Notice : PanelContainer
{
    private const double AlertSeconds = 4;

    private readonly FieldPicking _picking;
    private readonly Label _text = new();
    private string? _alert;
    private double _alertSeconds;

    public Notice(FarmSimulation simulation, PlayerOrders orders, FieldPicking picking)
    {
        _picking = picking;
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_text);
        picking.Changed += ShowNow;
        orders.Given += Alert;
        orders.Warned += (vehicle, entry) => Alert($"{vehicle.Name}, {HudText.Name(entry.Step!, simulation)}: {HudText.Problem(entry)}");
        orders.JobAbandoned += job => Alert($"{job.Field.Pixels.Field.Name}: nobody is left on job {HudText.JobNumber(job)}");
        picking.Refused += Alert;
        ShowNow();
    }

    private void Alert(string? text)
    {
        _alert = text;
        _alertSeconds = AlertSeconds;
        ShowNow();
    }

    public override void _Process(double delta)
    {
        if (_alert is null || (_alertSeconds -= delta) > 0) return;
        _alert = null;
        ShowNow();
    }

    private void ShowNow()
    {
        var text = _alert ?? (_picking.Vehicle is not { } vehicle ? null
            : _picking.Purpose == PickPurpose.Work ? $"{vehicle.Name}: click fields to add. Esc to finish."
            : $"{vehicle.Name}: click the field with the job to wait for. Esc to cancel.");
        Visible = text is not null;
        _text.Text = text ?? "";
        _text.AddThemeColorOverride("font_color", _alert is null ? HudTheme.Text : HudTheme.Alert);
    }
}
