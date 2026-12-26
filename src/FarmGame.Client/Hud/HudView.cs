using System.Globalization;
using FarmGame.Client.Style;
using FarmGame.Client.Terrain;
using FarmGame.Client.Time;
using FarmGame.Core.Ground;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Date, game speed and map layers. Also handles their keys.</summary>
public sealed partial class HudView : CanvasLayer
{
    private readonly FarmSimulation _simulation;
    private readonly GameClock _clock;
    private readonly HeightKey _heights;
    private readonly Label _time = new();
    private readonly Label _performance = new();
    private readonly VBoxContainer _key = new();
    private readonly Button[] _speedButtons;
    private readonly Button[] _layerButtons;
    private int _speedBeforePause;
    private long _shownMinute = -1;
    private double _untilPerformance;

    private readonly record struct HeightKey(float MinMetres, float MaxMetres);

    public HudView(FarmSimulation simulation, GameClock clock, MapSurface surface)
    {
        _simulation = simulation;
        _clock = clock;
        _heights = new HeightKey(surface.Heights.MinMetres, surface.Heights.MaxMetres);
        _speedBeforePause = clock.Speed;

        var root = new MarginContainer { Theme = HudTheme.Create(), MouseFilter = Control.MouseFilterEnum.Ignore };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" }) root.AddThemeConstantOverride($"margin_{side}", 2 * HudTheme.Gap);
        AddChild(root);

        _time.CustomMinimumSize = new Vector2(120, 0);
        var speeds = new HBoxContainer();
        speeds.AddChild(_time);
        _speedButtons = GameClock.Speeds.Select(speed => Toggle(SpeedName(speed), () => SetSpeed(speed))).ToArray();
        foreach (var button in _speedButtons) speeds.AddChild(button);
        root.AddChild(Panel(speeds, Control.SizeFlags.ShrinkCenter, Control.SizeFlags.ShrinkEnd));

        var layers = new VBoxContainer();
        var layerRow = new HBoxContainer();
        _layerButtons = Enum.GetValues<MapLayer>().Select(layer => Toggle(LayerName(layer), () => ShownLayer = layer)).ToArray();
        foreach (var button in _layerButtons) layerRow.AddChild(button);
        layers.AddChild(layerRow);
        layers.AddChild(_key);
        root.AddChild(Panel(layers, Control.SizeFlags.ShrinkEnd, Control.SizeFlags.ShrinkBegin));

        root.AddChild(Panel(_performance, Control.SizeFlags.ShrinkBegin, Control.SizeFlags.ShrinkBegin));

        SetSpeed(clock.Speed);
        ShownLayer = MapLayer.None;
    }

    /// <summary>The map layer the player has chosen.</summary>
    public MapLayer ShownLayer
    {
        get;
        set
        {
            field = value;
            for (var i = 0; i < _layerButtons.Length; i++) _layerButtons[i].SetPressedNoSignal(i == (int)value);
            ShowKey();
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.PhysicalKeycode == Key.Space) SetSpeed(_clock.Speed == 0 ? _speedBeforePause : 0);
        else if (key.PhysicalKeycode is >= Key.Key1 and <= Key.Key6) SetSpeed(GameClock.Speeds[(int)(key.PhysicalKeycode - Key.Key0)]);
        else if (key.PhysicalKeycode == Key.Tab) ShownLayer = (MapLayer)(((int)ShownLayer + 1) % _layerButtons.Length);
        else return;
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        var minute = _simulation.NowMs / 60_000;
        if (minute != _shownMinute)
        {
            _shownMinute = minute;
            _time.Text = $"Day {minute / 1440 + 1}  {minute / 60 % 24:00}:{minute % 60:00}";
        }

        _untilPerformance -= delta;
        if (_untilPerformance > 0) return;
        _untilPerformance = 0.5;
        _performance.Text = string.Create(CultureInfo.InvariantCulture,
            $"{Engine.GetFramesPerSecond():0} FPS   simulation {_clock.LastAdvanceMs:0.0} ms{(_clock.IsBehind ? " (behind)" : "")}");
    }

    private void SetSpeed(int speed)
    {
        if (speed != 0) _speedBeforePause = speed;
        _clock.Speed = speed;
        for (var i = 0; i < _speedButtons.Length; i++) _speedButtons[i].SetPressedNoSignal(GameClock.Speeds[i] == speed);
    }

    private void ShowKey()
    {
        foreach (var child in _key.GetChildren()) child.QueueFree();
        _key.Visible = ShownLayer != MapLayer.None;
        switch (ShownLayer)
        {
            case MapLayer.GroundCover:
                foreach (var cover in Enum.GetValues<GroundCover>())
                    if (cover != GroundCover.Unfarmed) _key.AddChild(KeyRow(Palette.Layer(cover), Palette.Name(cover)));
                break;
            case MapLayer.Height:
                _key.AddChild(KeyRow(Palette.LayerHigh, $"{_heights.MaxMetres:0} m"));
                _key.AddChild(KeyRow(Palette.LayerLow, $"{_heights.MinMetres:0} m"));
                break;
        }
    }

    private static HBoxContainer KeyRow(Color colour, string text)
    {
        var row = new HBoxContainer();
        row.AddChild(new ColorRect { Color = colour, CustomMinimumSize = new Vector2(18, 18), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter });
        row.AddChild(new Label { Text = text });
        return row;
    }

    private static Button Toggle(string text, Action pressed)
    {
        var button = new Button { Text = text, ToggleMode = true, FocusMode = Control.FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }

    private static PanelContainer Panel(Control content, Control.SizeFlags horizontal, Control.SizeFlags vertical)
    {
        var panel = new PanelContainer { SizeFlagsHorizontal = horizontal, SizeFlagsVertical = vertical };
        panel.AddChild(content);
        return panel;
    }

    private static string SpeedName(int speed) => speed switch
    {
        0 => "Pause",
        < 60 => $"{speed}×",
        < 3600 => $"{speed / 60} min/s",
        < 86400 => $"{speed / 3600} h/s",
        _ => $"{speed / 86400} day/s",
    };

    private static string LayerName(MapLayer layer) => layer switch
    {
        MapLayer.None => "Normal",
        MapLayer.GroundCover => "Ground cover",
        MapLayer.Height => "Height",
        _ => throw new ArgumentOutOfRangeException(nameof(layer), layer, null),
    };
}
