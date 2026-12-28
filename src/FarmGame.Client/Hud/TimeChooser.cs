using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Chooses a future day and full hour. Hidden until it is opened.</summary>
public sealed partial class TimeChooser : VBoxContainer
{
    private const long HourMs = 3_600_000, DayMs = 24 * HourMs;

    private readonly FarmSimulation _simulation;
    private readonly Label _day = new() { HorizontalAlignment = HorizontalAlignment.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private readonly Label _hour = new() { HorizontalAlignment = HorizontalAlignment.Center, SizeFlagsHorizontal = SizeFlags.ExpandFill };
    private long _chosenMs;

    /// <param name="chosen">Called with the time, as milliseconds of the simulation.</param>
    public TimeChooser(FarmSimulation simulation, Action<long> chosen)
    {
        _simulation = simulation;
        Visible = false;
        var steppers = new GridContainer { Columns = 4 };
        AddStepper(steppers, "Day", _day, DayMs);
        AddStepper(steppers, "Hour", _hour, HourMs);
        AddChild(steppers);
        var buttons = new HBoxContainer();
        AddButton(buttons, "Add", "", () =>
        {
            Refresh();
            Visible = false;
            chosen(_chosenMs);
        });
        AddButton(buttons, "Cancel", "", () => Visible = false);
        AddChild(buttons);
    }

    /// <summary>The next full hour.</summary>
    private long EarliestMs => (_simulation.NowMs / HourMs + 1) * HourMs;

    public void Open()
    {
        _chosenMs = EarliestMs;
        Visible = true;
        Refresh();
    }

    /// <summary>Moves on with the clock if the chosen time has passed.</summary>
    public void Refresh()
    {
        if (!Visible) return;
        _chosenMs = Math.Max(_chosenMs, EarliestMs);
        var time = _simulation.DateAt(_chosenMs);
        (_day.Text, _hour.Text) = (HudText.Date(time), HudText.Time(time));
    }

    private void AddStepper(GridContainer steppers, string unit, Label shown, long stepMs)
    {
        steppers.AddChild(new Label { Text = unit, ThemeTypeVariation = HudTheme.Muted });
        AddButton(steppers, "−", $"One {unit.ToLowerInvariant()} earlier", () => Step(-stepMs));
        steppers.AddChild(shown);
        AddButton(steppers, "+", $"One {unit.ToLowerInvariant()} later", () => Step(stepMs));
    }

    private void Step(long ms)
    {
        _chosenMs += ms;
        Refresh();
    }

    private static void AddButton(Container row, string text, string tooltip, Action pressed)
    {
        var button = new Button { Text = text, TooltipText = tooltip, FocusMode = FocusModeEnum.None };
        button.Pressed += pressed;
        row.AddChild(button);
    }
}
