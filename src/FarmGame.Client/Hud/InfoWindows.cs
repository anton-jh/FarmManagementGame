using FarmGame.Client.Orders;
using FarmGame.Client.Vehicles;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// The open windows, back to front. The front one decides what is marked on the map. Those that aren't pinned make way
/// for the next one.
/// </summary>
public sealed partial class InfoWindows : Control
{
    private const double RefreshSeconds = 0.25;
    private const ulong DoublePressMs = 500;

    private readonly FarmSimulation _simulation;
    private readonly PlayerOrders _orders;
    private readonly SpotOrders _spotOrders;
    private readonly Planning _planning;
    private readonly VehicleMenu _menu;
    private readonly OrderDrag _drag;
    private readonly HeightField _heights;
    private readonly MachineModels _models;
    private readonly IReadOnlyList<Control> _keepClearOf;
    private readonly List<(object Subject, InfoWindow Window)> _open = [];

    /// <summary>New windows, whose size is known once they have been laid out, and the spots clicked for them.</summary>
    private readonly List<(InfoWindow Window, Vector2? Spot)> _toPlace = [];

    private double _untilRefresh;
    private ulong _escapedAtMs;

    /// <param name="keepClearOf">What else is shown over the map where windows can be.</param>
    public InfoWindows(FarmSimulation simulation, PlayerOrders orders, SpotOrders spotOrders, Planning planning, VehicleMenu menu, OrderDrag drag, HeightField heights, MachineModels models, IReadOnlyList<Control> keepClearOf)
    {
        _simulation = simulation;
        _orders = orders;
        _spotOrders = spotOrders;
        _planning = planning;
        _menu = menu;
        _drag = drag;
        _heights = heights;
        _models = models;
        _keepClearOf = keepClearOf;
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += () => _open.ForEach(w => w.Window.Fit());
    }

    public InfoWindow? Front => _open.Count > 0 ? _open[^1].Window : null;

    /// <summary>The <see cref="Vehicle"/>, <see cref="FarmImplement"/>, <see cref="FarmyardArea"/> or <see cref="FieldPixels"/> the front window is about.</summary>
    public object? FrontSubject => _open.Count > 0 ? _open[^1].Subject : null;

    /// <summary>The vehicle the front window is about, if it is about one. Its path is shown on the map.</summary>
    public Vehicle? FrontVehicle => FrontSubject as Vehicle;

    /// <param name="spot">Where the player clicked on the map for it, if they did.</param>
    public InfoWindow Open(Vehicle vehicle, Vector2? spot = null) => Open(vehicle, spot, () => new VehicleWindow(vehicle, _simulation, _orders, _spotOrders, _planning, _models, _drag));

    /// <inheritdoc cref="Open(Vehicle, Vector2?)"/>
    public InfoWindow Open(FarmImplement implement, Vector2? spot = null) => Open(implement, spot, () => new ImplementWindow(implement, _simulation, _orders));

    /// <inheritdoc cref="Open(Vehicle, Vector2?)"/>
    public InfoWindow Open(FieldPixels field, Vector2? spot = null) => Open(field, spot, () => new FieldWindow(field, _simulation, _orders, _heights));

    /// <inheritdoc cref="Open(Vehicle, Vector2?)"/>
    public InfoWindow Open(FarmyardArea farmyard, Vector2? spot = null) => Open(farmyard, spot, () => new FarmyardWindow(farmyard, _simulation, _orders, _models, this, _menu, _drag));

    /// <summary>What the window at a screen position shows there and is about, or null if there is no window.</summary>
    public IEnumerable<object>? TargetsAt(Vector2 screen)
    {
        for (var i = _open.Count - 1; i >= 0; i--)
        {
            var (subject, window) = _open[i];
            if (!window.GetGlobalRect().HasPoint(screen)) continue;
            return window.MachineAt(screen) is { } machine ? [machine, subject] : [subject];
        }
        return null;
    }

    /// <summary>Closes the windows that aren't pinned, and the pinned ones too the second time in quick succession. False if there were none to close.</summary>
    public bool Escape()
    {
        var nowMs = Godot.Time.GetTicksMsec();
        var isSecond = nowMs - _escapedAtMs < DoublePressMs;
        _escapedAtMs = nowMs;
        return Close(w => isSecond || !w.IsPinned);
    }

    public override void _Process(double delta)
    {
        PlaceNew();
        _untilRefresh -= delta;
        if (_untilRefresh > 0) return;
        _untilRefresh = RefreshSeconds;
        foreach (var (_, window) in _open) window.Refresh();
    }

    private InfoWindow Open(object subject, Vector2? spot, Func<InfoWindow> create)
    {
        if (_open.Exists(w => w.Subject == subject))
        {
            BringToFront(subject);
            return _open[^1].Window;
        }
        Close(w => !w.IsPinned);
        var window = create();
        window.Closed += () => Close(w => w == window);
        window.Pressed += () => BringToFront(subject);
        // Laid out but not seen until it has its place.
        window.Modulate = Colors.Transparent;
        AddChild(window);
        _open.Add((subject, window));
        _toPlace.Add((window, spot));
        return window;
    }

    private void PlaceNew()
    {
        while (_toPlace is [var (window, spot), ..])
        {
            var taken = _keepClearOf.Where(c => c.IsVisibleInTree())
                .Concat(_open.Select(w => w.Window).Where(w => !_toPlace.Exists(p => p.Window == w)))
                .Select(c => c.GetGlobalRect() with { Position = c.GlobalPosition - GlobalPosition }).ToList();
            window.Position = WindowPlacement.Find(Size, window.Size, taken, spot);
            window.Modulate = Colors.White;
            _toPlace.RemoveAt(0);
        }
    }

    private bool Close(Predicate<InfoWindow> which)
    {
        foreach (var (_, window) in _open)
            if (which(window)) window.QueueFree();
        _toPlace.RemoveAll(w => which(w.Window));
        return _open.RemoveAll(w => which(w.Window)) > 0;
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
