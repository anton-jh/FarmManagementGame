using FarmGame.Client.Overlays;
using FarmGame.Client.Style;
using FarmGame.Core.Ground;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Names the overlay that is on, with its legend. Hidden without one.</summary>
public sealed partial class OverlayWindow : PanelContainer
{
    private readonly OverlayChoice _overlay;
    private readonly Label _name = new() { ThemeTypeVariation = HudTheme.Title, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly Dictionary<Overlay, Control> _legends;

    public OverlayWindow(OverlayChoice overlay, HeightScale heights)
    {
        _overlay = overlay;
        CustomMinimumSize = new Vector2(260, 0);

        var header = new HBoxContainer();
        header.AddChild(_name);
        var hide = new Button { Text = "Hide", FocusMode = FocusModeEnum.None };
        hide.Pressed += () => overlay.Shown = Overlay.None;
        header.AddChild(hide);

        var content = new VBoxContainer();
        content.AddChild(header);
        content.AddChild(new HSeparator());
        _legends = new Dictionary<Overlay, Control> { [Overlay.GroundCover] = CoverLegend(), [Overlay.Height] = HeightLegend(heights) };
        foreach (var legend in _legends.Values) content.AddChild(legend);
        content.AddChild(new Label { Text = "Hold the left mouse button to see the ground", ThemeTypeVariation = HudTheme.Muted });
        AddChild(content);
        overlay.Changed += ShowChosen;
        ShowChosen();
    }

    private void ShowChosen()
    {
        Visible = _overlay.Shown != Overlay.None;
        _name.Text = HudText.Name(_overlay.Shown);
        foreach (var (overlay, legend) in _legends) legend.Visible = overlay == _overlay.Shown;
        ResetSize();
    }

    private static InfoRows CoverLegend()
    {
        var rows = new InfoRows();
        rows.Begin();
        foreach (var cover in Enum.GetValues<GroundCover>())
            if (cover != GroundCover.Unfarmed) rows.Add(HudText.Name(cover), "", Palette.Overlay(cover));
        rows.End();
        return rows;
    }

    private static VBoxContainer HeightLegend(HeightScale scale)
    {
        var steps = new HBoxContainer();
        steps.AddThemeConstantOverride("separation", 2);
        for (var i = 0; i < scale.Steps; i++)
            steps.AddChild(new ColorRect { Color = Palette.HeightStep(i, scale.Steps), CustomMinimumSize = new Vector2(0, 20), SizeFlagsHorizontal = SizeFlags.ExpandFill });

        var numbers = new HBoxContainer();
        numbers.AddChild(new Label { Text = $"{scale.FromMetres} m", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        numbers.AddChild(new Label { Text = $"{scale.ToMetres} m" });

        var lines = new InfoRows();
        lines.Begin();
        lines.Add("Between contour lines", $"{scale.StepMetres} m");
        lines.End();

        var legend = new VBoxContainer();
        foreach (var part in (ReadOnlySpan<Control>)[steps, numbers, lines]) legend.AddChild(part);
        return legend;
    }
}
