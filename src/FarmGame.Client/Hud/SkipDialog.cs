using FarmGame.Client.Time;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Asks for the time to skip to. The game goes on behind it, so the time chosen can be over before the player confirms.</summary>
public sealed partial class SkipDialog : ConfirmationDialog
{
    private const long MinuteMs = 60_000, HourMs = 60 * MinuteMs, DayMs = 24 * HourMs;
    private const int MorningHour = 6;
    private const float ValueWidthPx = 130;

    private readonly FarmSimulation _simulation;
    private readonly GameClock _clock;
    private readonly Label _date = NewValue(), _time = NewValue();
    private readonly Label _ahead = new() { HorizontalAlignment = HorizontalAlignment.Center };
    private long _toMs;

    private SkipDialog(FarmSimulation simulation, GameClock clock, long toMs)
    {
        (_simulation, _clock, _toMs) = (simulation, clock, toMs);
        (Borderless, OkButtonText, CancelButtonText) = (true, "Skip (Enter)", "Cancel (Esc)");

        var quick = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        quick.AddChild(NewButton("In 1 hour", () => SkipTo(_simulation.NowMs + HourMs)));
        quick.AddChild(NewButton($"Next {MorningHour:00}:00", () => SkipTo(NextMorningMs(_simulation))));
        quick.AddChild(NewButton("In 1 week", () => SkipTo(_simulation.NowMs + 7 * DayMs)));

        var rows = new VBoxContainer();
        foreach (var part in (ReadOnlySpan<Control>)
                 [
                     new Label { Text = "Skip ahead", ThemeTypeVariation = HudTheme.Title },
                     new Label { Text = "Stops early if a vehicle needs you", ThemeTypeVariation = HudTheme.Muted },
                     quick,
                     new HSeparator(),
                     Row(_date, [("−1 month", () => MoveMonths(-1)), ("−1 week", () => Move(-7 * DayMs)), ("−1 day", () => Move(-DayMs))], [("+1 day", () => Move(DayMs)), ("+1 week", () => Move(7 * DayMs)), ("+1 month", () => MoveMonths(1))]),
                     Row(_time, [("−1 h", () => Move(-HourMs)), ("−15 min", () => Move(-15 * MinuteMs))], [("+15 min", () => Move(15 * MinuteMs)), ("+1 h", () => Move(HourMs))]),
                     _ahead,
                 ])
            rows.AddChild(part);
        AddChild(rows);

        Confirmed += () => SkipTo(_toMs);
        VisibilityChanged += () =>
        {
            if (!Visible) QueueFree();
        };
    }

    /// <param name="toMs">The time to start with, or null for the next morning.</param>
    public static void Open(Node owner, FarmSimulation simulation, GameClock clock, long? toMs = null)
    {
        var dialog = new SkipDialog(simulation, clock, toMs ?? NextMorningMs(simulation));
        owner.AddChild(dialog);
        dialog.ShowTime();
        dialog.PopupCentered();
    }

    public override void _Process(double delta) => ShowTime();

    private void ShowTime()
    {
        var aheadMs = _toMs - _simulation.NowMs;
        var to = _simulation.DateAt(_toMs);
        _date.Text = HudText.Date(to);
        _time.Text = HudText.Time(to);
        _ahead.Text = aheadMs > 0 ? $"In {HudText.LongDuration(aheadMs)}" : "Already past";
        _ahead.ThemeTypeVariation = aheadMs > 0 ? HudTheme.Muted : HudTheme.Problem;
        GetOkButton().Disabled = aheadMs <= 0;
    }

    private void SkipTo(long ms)
    {
        if (_clock.StartSkip(ms)) Hide();
    }

    /// <summary>No further back than to the start of the farm's calendar.</summary>
    private void Move(long ms) => _toMs = Math.Max(0, _toMs + ms);

    private void MoveMonths(int months)
    {
        var to = _simulation.DateAt(_toMs);
        Move((long)(to.AddMonths(months) - to).TotalMilliseconds);
    }

    private static long NextMorningMs(FarmSimulation simulation)
    {
        var now = simulation.DateAt(simulation.NowMs);
        var morning = now.Date.AddHours(MorningHour);
        if (morning <= now) morning = morning.AddDays(1);
        return simulation.NowMs + (long)(morning - now).TotalMilliseconds;
    }

    private static HBoxContainer Row(Label value, IEnumerable<(string Text, Action Pressed)> back, IEnumerable<(string Text, Action Pressed)> ahead)
    {
        var row = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        foreach (var (text, pressed) in back) row.AddChild(NewButton(text, pressed));
        row.AddChild(value);
        foreach (var (text, pressed) in ahead) row.AddChild(NewButton(text, pressed));
        return row;
    }

    private static Label NewValue() => new() { ThemeTypeVariation = HudTheme.Title, HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(ValueWidthPx, 0) };

    private static Button NewButton(string text, Action pressed)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }
}
