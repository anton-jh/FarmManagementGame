using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// The steps in a vehicle's queue: what, when, and buttons to move them up or down or remove them. Rows are kept and
/// reused. A button always means the step its row shows, even if the queue has changed since.
/// </summary>
public sealed partial class QueueRows : VBoxContainer
{
    private sealed record Row(HBoxContainer Box, Label Name, Label Value, Button Up, Button Down)
    {
        public StepId Step { get; set; }
    }

    private readonly List<Row> _rows = [];
    private readonly Action<StepId, int> _moved;
    private readonly Action<StepId> _removed;

    /// <param name="moved">Called with a step and by how many places it is to move.</param>
    /// <param name="removed">Called with a step.</param>
    public QueueRows(Action<StepId, int> moved, Action<StepId> removed)
    {
        _moved = moved;
        _removed = removed;
        AddThemeConstantOverride("separation", HudTheme.Gap / 2);
    }

    /// <param name="describe">What to say about a step.</param>
    public void Show(IReadOnlyList<VehicleStep> steps, Func<VehicleStep, (string Name, string Value, bool IsAlert)> describe)
    {
        while (_rows.Count < steps.Count) _rows.Add(NewRow());
        for (var i = 0; i < _rows.Count; i++)
        {
            var row = _rows[i];
            row.Box.Visible = i < steps.Count;
            if (i >= steps.Count) continue;
            row.Step = steps[i].Id;
            var (name, value, isAlert) = describe(steps[i]);
            row.Name.Text = name;
            row.Value.Text = value;
            row.Value.AddThemeColorOverride("font_color", isAlert ? HudTheme.Alert : HudTheme.MutedText);
            row.Up.Disabled = i == 0;
            row.Down.Disabled = i == steps.Count - 1;
        }
    }

    private Row NewRow()
    {
        Row row = null!;
        row = new Row(new HBoxContainer(),
            new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill },
            new Label { HorizontalAlignment = HorizontalAlignment.Right },
            NewButton("↑", "Move up", () => _moved(row.Step, -1)),
            NewButton("↓", "Move down", () => _moved(row.Step, 1)));
        foreach (var part in (ReadOnlySpan<Control>)[row.Name, row.Value, row.Up, row.Down, NewButton("×", "Remove", () => _removed(row.Step))]) row.Box.AddChild(part);
        AddChild(row.Box);
        return row;
    }

    private static Button NewButton(string text, string tooltip, Action pressed)
    {
        var button = new Button { Text = text, TooltipText = tooltip, FocusMode = FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }
}
