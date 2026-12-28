using FarmGame.Core.FieldWork;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>What to show about one entry of a queue.</summary>
/// <param name="Implements">Those that can be switched off or on for it; none hides the button.</param>
/// <param name="Timing">Null for something that isn't an order.</param>
public readonly record struct QueueRow<TId>(
    TId Id, string Name, string Value, bool IsAlert, bool CanMoveUp, bool CanMoveDown, IReadOnlyList<ImplementSwitch> Implements, OrderTiming? Timing = null) where TId : struct;

public readonly record struct ImplementSwitch(ImplementId Id, string Name, bool IsOn);

/// <summary>
/// The entries of a queue: what, when, and buttons to move them up or down or remove them. Rows are kept and
/// reused. A button always means the entry its row shows, even if the queue has changed since.
/// </summary>
public sealed class QueueRows<TId> where TId : struct
{
    private sealed record Row(HBoxContainer Box, TextureRect Icon, Label Name, Label Value, MenuButton Implements, Button Up, Button Down)
    {
        public QueueRow<TId> Shown { get; set; }
    }

    private readonly List<Row> _rows = [];
    private readonly VBoxContainer _box = new();
    private readonly Action<TId, int> _moved;
    private readonly Action<TId> _removed;
    private readonly Action<TId, ImplementSwitch>? _switched;

    /// <param name="moved">Called with an entry and by how many places it is to move.</param>
    /// <param name="removed">Called with an entry.</param>
    /// <param name="switched">Called with an entry and an implement as it is to be.</param>
    public QueueRows(Action<TId, int> moved, Action<TId> removed, Action<TId, ImplementSwitch>? switched = null)
    {
        (_moved, _removed, _switched) = (moved, removed, switched);
        _box.AddThemeConstantOverride("separation", HudTheme.Gap / 2);
    }

    public Control Control => _box;

    /// <param name="describe">What to show in each place.</param>
    public void Show(int count, Func<int, QueueRow<TId>> describe)
    {
        while (_rows.Count < count) _rows.Add(NewRow());
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            row.Box.Visible = i < count;
            if (i >= count) continue;
            var shown = row.Shown = describe(i);
            row.Icon.Visible = shown.Timing is not null;
            if (shown.Timing is { } timing) row.Icon.Texture = OrderMark.Icon(timing, row.Icon);
            row.Name.Text = shown.Name;
            row.Value.Text = shown.Value;
            row.Value.AddThemeColorOverride("font_color", shown.IsAlert ? HudTheme.Alert : HudTheme.MutedText);
            row.Implements.Visible = shown.Implements.Count > 0;
            row.Up.Disabled = !shown.CanMoveUp;
            row.Down.Disabled = !shown.CanMoveDown;
        }
    }

    private Row NewRow()
    {
        Row row = null!;
        row = new Row(new HBoxContainer(),
            new TextureRect { StretchMode = TextureRect.StretchModeEnum.KeepCentered },
            new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill },
            new Label { HorizontalAlignment = HorizontalAlignment.Right },
            HudMenu.Create("⋯", "Implements to use", () => row.Shown.Implements.Select(i => new HudMenuItem(i.Name, () => _switched!(row.Shown.Id, i with { IsOn = !i.IsOn }), IsChecked: i.IsOn))),
            NewButton("↑", "Move up", () => _moved(row.Shown.Id, -1)),
            NewButton("↓", "Move down", () => _moved(row.Shown.Id, 1)));
        foreach (var part in (ReadOnlySpan<Control>)[row.Icon, row.Name, row.Value, row.Implements, row.Up, row.Down, NewButton("×", "Remove", () => _removed(row.Shown.Id))])
            row.Box.AddChild(part);
        _box.AddChild(row.Box);
        return row;
    }

    private static Button NewButton(string text, string tooltip, Action pressed)
    {
        var button = new Button { Text = text, TooltipText = tooltip, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }
}
