using FarmGame.Client.Orders;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// The selected machine in short, in the bottom right corner. It always has the same size, and windows open clear of its
/// place, so that it never moves or covers one as it comes and goes. The planning view shows the selected vehicle itself.
/// </summary>
public sealed partial class SelectionCard : PanelContainer
{
    public const float HeightPx = 148;

    private const float WidthPx = 320;
    private const double RefreshSeconds = 0.25;

    private readonly FarmSimulation _simulation;
    private readonly PlayerOrders _orders;
    private readonly Selection _selection;
    private readonly Planning _planning;
    private readonly Label _name = new() { ThemeTypeVariation = HudTheme.Title, SizeFlagsHorizontal = SizeFlags.ExpandFill, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
    private readonly GridContainer _rows = new() { Columns = 2 };
    private double _untilRefresh;

    public SelectionCard(FarmSimulation simulation, PlayerOrders orders, Selection selection, Planning planning, InfoWindows windows)
    {
        (_simulation, _orders, _selection, _planning) = (simulation, orders, selection, planning);
        CustomMinimumSize = new Vector2(WidthPx, HeightPx);
        // The mouse wheel doesn't zoom the map behind it.
        MouseForcePassScrollEvents = false;

        var details = new Button { Text = "Details", TooltipText = "Or double-click the machine", FocusMode = FocusModeEnum.None };
        details.Pressed += () =>
        {
            switch (selection.Machine)
            {
                case Vehicle vehicle:
                    windows.Open(vehicle);
                    break;
                case FarmImplement implement:
                    windows.Open(implement);
                    break;
            }
        };
        var header = new HBoxContainer();
        header.AddChild(_name);
        header.AddChild(details);
        _rows.AddThemeConstantOverride("h_separation", 2 * HudTheme.Gap);
        _rows.AddThemeConstantOverride("v_separation", HudTheme.Gap / 2);
        var content = new VBoxContainer();
        foreach (var part in (ReadOnlySpan<Control>)[header, new HSeparator(), _rows]) content.AddChild(part);
        AddChild(content);

        planning.Changed += Refresh;
        orders.Given += _ => Refresh();
        Refresh();
    }

    public override void _Process(double delta)
    {
        if ((_untilRefresh -= delta) <= 0) Refresh();
    }

    private void Refresh()
    {
        _untilRefresh = RefreshSeconds;
        Visible = _selection.Machine is not null && !_planning.IsOpen;
        if (!Visible) return;
        switch (_selection.Machine)
        {
            case Vehicle vehicle:
                _name.Text = vehicle.Name;
                Show(RowsOf(vehicle));
                break;
            case FarmImplement implement:
                _name.Text = implement.Implement.Name;
                Show([("Kind", HudText.Name(implement.Implement.Kind)), ("Where", HudText.PlaceOf(implement, _simulation))]);
                break;
        }
    }

    private List<(string Name, string Value)> RowsOf(Vehicle vehicle)
    {
        var rows = new List<(string, string)> { ("Now", HudText.Doing(vehicle, _simulation)) };
        if (HudText.EndMs(vehicle, _orders) is { } endMs) rows.Add((HudText.EndName(vehicle), HudText.When(_simulation.DateAt(endMs), _simulation.DateAt(_simulation.NowMs))));
        if (vehicle.Steps.Count > 1) rows.Add(("Next", HudText.Name(vehicle, 1, _simulation)));
        return rows;
    }

    private void Show(List<(string Name, string Value)> rows)
    {
        while (_rows.GetChildCount() < 2 * rows.Count)
        {
            _rows.AddChild(new Label { ThemeTypeVariation = HudTheme.Muted });
            // Cut short, as a long one would make the card wider.
            _rows.AddChild(new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalAlignment = HorizontalAlignment.Right, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis });
        }
        for (var i = 0; i < _rows.GetChildCount(); i++)
        {
            var label = _rows.GetChild<Label>(i);
            label.Visible = i < 2 * rows.Count;
            if (label.Visible) label.Text = i % 2 == 0 ? rows[i / 2].Name : rows[i / 2].Value;
        }
    }
}
