using FarmGame.Client.Overlays;
using FarmGame.Client.Time;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Date, game speed or the skip under way, and overlays in one row, with the timeline or the planning view below it.</summary>
public sealed partial class BottomPanel : PanelContainer
{
    private readonly FarmSimulation _simulation;
    private readonly GameClock _clock;
    private readonly OverlayChoice _overlay;
    private readonly Label _date = new() { ThemeTypeVariation = HudTheme.Title, CustomMinimumSize = new Vector2(170, 0) };
    private readonly Label _behind = new() { Text = "Running behind", ThemeTypeVariation = HudTheme.Muted, Visible = false };
    private readonly Button[] _speeds;
    private readonly Control _speedChoice;
    private readonly SkipStatus _skip;
    private readonly Button[] _overlays;
    private readonly Label _stored = new() { ThemeTypeVariation = HudTheme.Muted, TooltipText = "Grain stored at the farmyard", MouseFilter = MouseFilterEnum.Stop };
    private long _shownStoredGrams = -1;
    private long _shownMinute = -1;
    private int _shownSpeed = -1;

    public BottomPanel(FarmSimulation simulation, GameClock clock, OverlayChoice overlay, PlanView plan, Planning planning, Action openMenu, Action openSkip)
    {
        _simulation = simulation;
        _clock = clock;
        _overlay = overlay;
        ThemeTypeVariation = HudTheme.BottomBar;

        var strip = new HBoxContainer();
        strip.AddChild(_date);
        _speeds = GameClock.Speeds.Select(speed => Toggle(HudText.Speed(speed), () => clock.Speed = speed)).ToArray();
        _speedChoice = new HBoxContainer();
        _speedChoice.AddChild(Group(_speeds));
        var skip = new Button { Text = "Skip…", TooltipText = "Skip ahead to a time (T)", FocusMode = FocusModeEnum.None };
        skip.Pressed += openSkip;
        _speedChoice.AddChild(skip);
        strip.AddChild(_speedChoice);
        strip.AddChild(_skip = new SkipStatus(simulation, clock) { Visible = false });
        strip.AddChild(_behind);
        strip.AddChild(_stored);
        strip.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        strip.AddChild(new Label { Text = "Overlay", ThemeTypeVariation = HudTheme.Muted });
        _overlays = Enum.GetValues<Overlay>().Select(o => Toggle(HudText.Name(o), () => overlay.Shown = o)).ToArray();
        strip.AddChild(Group(_overlays));
        var fold = Toggle("Timeline", () =>
        {
            planning.IsOpen = false;
            plan.Visible = !plan.Visible;
        });
        var open = Toggle("Plan", () => planning.IsOpen = !planning.IsOpen);
        open.ThemeTypeVariation = HudTheme.PlanToggle;
        plan.VisibilityChanged += () => fold.SetPressedNoSignal(plan.Visible);
        planning.Changed += () =>
        {
            open.SetPressedNoSignal(planning.IsOpen);
            ThemeTypeVariation = planning.IsOpen ? HudTheme.PlanningBar : HudTheme.BottomBar;
        };
        fold.SetPressedNoSignal(true);
        strip.AddChild(new VSeparator());
        strip.AddChild(Group([fold, open]));
        strip.AddChild(new VSeparator());
        var menu = new Button { Text = "Menu", FocusMode = FocusModeEnum.None };
        menu.Pressed += openMenu;
        strip.AddChild(menu);

        var margin = new MarginContainer();
        foreach (var side in new[] { "left", "right" }) margin.AddThemeConstantOverride($"margin_{side}", 2 * HudTheme.Gap);
        foreach (var side in new[] { "top", "bottom" }) margin.AddThemeConstantOverride($"margin_{side}", HudTheme.Gap);
        margin.AddChild(strip);

        var rows = new VBoxContainer();
        rows.AddThemeConstantOverride("separation", 0);
        rows.AddChild(margin);
        rows.AddChild(plan);
        AddChild(rows);

        overlay.Changed += ShowOverlay;
        ShowOverlay();
    }

    public override void _Process(double delta)
    {
        var minute = _simulation.NowMs / 60_000;
        if (minute != _shownMinute)
        {
            _shownMinute = minute;
            _date.Text = HudText.DateTime(_simulation.DateAt(_simulation.NowMs));
        }
        if (_simulation.BinSite.Grain.Grams != _shownStoredGrams)
        {
            _shownStoredGrams = _simulation.BinSite.Grain.Grams;
            _stored.Text = $"Stored {HudText.Tonnes(_shownStoredGrams)}";
        }
        if (_clock.Speed != _shownSpeed) ShowSpeed();
        var isSkipping = _clock.Skip is not null;
        (_speedChoice.Visible, _skip.Visible) = (!isSkipping, isSkipping);
        _behind.Visible = _clock.IsBehind && !isSkipping;
    }

    private void ShowSpeed()
    {
        _shownSpeed = _clock.Speed;
        for (var i = 0; i < _speeds.Length; i++) _speeds[i].SetPressedNoSignal(GameClock.Speeds[i] == _clock.Speed);
    }

    private void ShowOverlay()
    {
        for (var i = 0; i < _overlays.Length; i++) _overlays[i].SetPressedNoSignal(i == (int)_overlay.Shown);
    }

    private static HBoxContainer Group(Button[] buttons)
    {
        var group = new HBoxContainer();
        group.AddThemeConstantOverride("separation", 1);
        foreach (var button in buttons) group.AddChild(button);
        return group;
    }

    private Button Toggle(string text, Action pressed)
    {
        var button = new Button { Text = text, ToggleMode = true, FocusMode = FocusModeEnum.None };
        button.Pressed += () =>
        {
            pressed();
            // Pressing the choice that is already on would otherwise switch its button off.
            ShowSpeed();
            ShowOverlay();
        };
        return button;
    }
}
