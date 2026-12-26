using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>The open windows, back to front. The front one decides what is marked on the map.</summary>
public sealed partial class InfoWindows : Control
{
    private const double RefreshSeconds = 0.25;
    private const float FirstPlacePx = 220;
    private const float CascadePx = 36;
    private const int CascadeLength = 6;

    private readonly FarmSimulation _simulation;
    private readonly HeightField _heights;
    private readonly List<(object Subject, InfoWindow Window)> _open = [];
    private double _untilRefresh;
    private int _opened;

    public InfoWindows(FarmSimulation simulation, HeightField heights)
    {
        _simulation = simulation;
        _heights = heights;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public InfoWindow? Front => _open.Count > 0 ? _open[^1].Window : null;

    /// <summary>The machine the front window is about, if it is about one.</summary>
    public Machine? FrontMachine => _open.Count > 0 ? _open[^1].Subject as Machine : null;

    public void Open(Machine machine) => Open(machine, () => new MachineWindow(machine, _simulation));

    public void Open(FieldPixels field) => Open(field, () => new FieldWindow(field, _simulation, _heights));

    public bool CloseFront()
    {
        if (_open.Count == 0) return false;
        Close(_open[^1].Subject);
        return true;
    }

    public override void _Process(double delta)
    {
        _untilRefresh -= delta;
        if (_untilRefresh > 0) return;
        _untilRefresh = RefreshSeconds;
        foreach (var (_, window) in _open) window.Refresh();
    }

    private void Open(object subject, Func<InfoWindow> create)
    {
        if (_open.Exists(w => w.Subject == subject))
        {
            BringToFront(subject);
            return;
        }
        var window = create();
        window.Closed += () => Close(subject);
        window.Pressed += () => BringToFront(subject);
        window.Position = new Vector2(HudTheme.Gap, FirstPlacePx) + Vector2.One * (_opened++ % CascadeLength * CascadePx);
        AddChild(window);
        _open.Add((subject, window));
    }

    private void Close(object subject)
    {
        var at = _open.FindIndex(w => w.Subject == subject);
        _open[at].Window.QueueFree();
        _open.RemoveAt(at);
    }

    private void BringToFront(object subject)
    {
        var at = _open.FindIndex(w => w.Subject == subject);
        var window = _open[at];
        if (at == _open.Count - 1) return;
        _open.RemoveAt(at);
        _open.Add(window);
        window.Window.MoveToFront();
    }
}
