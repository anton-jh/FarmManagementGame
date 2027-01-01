using FarmGame.Client.Time;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>How far a skip has come, in place of the game speeds.</summary>
public sealed partial class SkipStatus : HBoxContainer
{
    private const float TextWidthPx = 250;

    private static readonly Vector2 BarSizePx = new(180, 12);

    private readonly FarmSimulation _simulation;
    private readonly GameClock _clock;
    private readonly Label _text = new() { CustomMinimumSize = new Vector2(TextWidthPx, 0) };
    private readonly ProgressBar _bar = new() { MaxValue = 1, Step = 0, ShowPercentage = false, CustomMinimumSize = BarSizePx, SizeFlagsVertical = SizeFlags.ShrinkCenter };
    private TimeSkip? _shown;
    private bool _isLookingAhead;

    public SkipStatus(FarmSimulation simulation, GameClock clock)
    {
        (_simulation, _clock) = (simulation, clock);
        var stop = new Button { Text = "Stop (Esc)", FocusMode = FocusModeEnum.None };
        stop.Pressed += () => clock.Speed = 0;
        foreach (var part in (ReadOnlySpan<Control>)[_text, _bar, stop]) AddChild(part);
    }

    public override void _Process(double delta)
    {
        if (_clock.Skip is not { } skip) return;
        _bar.Value = skip.Progress;
        if (skip == _shown && skip.IsLookingAhead == _isLookingAhead) return;
        (_shown, _isLookingAhead) = (skip, skip.IsLookingAhead);
        _text.Text = _isLookingAhead ? "Looking ahead…" : $"Skipping to {HudText.DateTime(_simulation.DateAt(skip.ToMs))}";
    }
}
