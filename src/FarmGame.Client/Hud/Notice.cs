using FarmGame.Client.Orders;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>A line at the top of the view: what a click does while picking fields, or why the last command was refused.</summary>
public sealed partial class Notice : PanelContainer
{
    private const double RefusalSeconds = 4;

    private readonly FieldPicking _picking;
    private readonly Label _text = new();
    private string? _refusal;
    private double _refusalSeconds;

    public Notice(PlayerOrders orders, FieldPicking picking)
    {
        _picking = picking;
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_text);
        picking.Changed += ShowNow;
        orders.Given += refusal =>
        {
            _refusal = refusal;
            _refusalSeconds = RefusalSeconds;
            ShowNow();
        };
        ShowNow();
    }

    public override void _Process(double delta)
    {
        if (_refusal is null || (_refusalSeconds -= delta) > 0) return;
        _refusal = null;
        ShowNow();
    }

    private void ShowNow()
    {
        var text = _refusal ?? (_picking.Vehicle is { } vehicle ? $"{vehicle.Name}: click fields to add {HudText.Name(_picking.Kind).ToLowerInvariant()}. Esc to finish." : null);
        Visible = text is not null;
        _text.Text = text ?? "";
        _text.AddThemeColorOverride("font_color", _refusal is null ? HudTheme.Text : HudTheme.Alert);
    }
}
