using FarmGame.Client.Orders;
using FarmGame.Client.Vehicles;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// The open windows, back to front. The front one is marked on the map if it is about a field. Those that aren't pinned make way
/// for the next one.
/// </summary>
public sealed partial class InfoWindows : Control
{
    private const double RefreshSeconds = 0.25;
    private const ulong DoublePressMs = 500;

    private readonly FarmSimulation _simulation;
    private readonly PlayerOrders _orders;
    private readonly SpotOrders _spotOrders;
    private readonly Selection _selection;
    private readonly Planning _planning;
    private readonly VehicleMenu _menu;
    private readonly OrderDrag _drag;
    private readonly HeightField _heights;
    private readonly MachineModels _models;
    private readonly IReadOnlyList<Control> _keepClearOf;
    private readonly List<(object Subject, InfoWindow Window)> _open = [];

    /// <summary>New windows, whose size is known once they have been laid out.</summary>
    private readonly List<InfoWindow> _toPlace = [];

    /// <summary>The width that the places of the windows are for.</summary>
    private float _widthPx;

    private double _untilRefresh;
    private ulong _escapedAtMs;

    /// <param name="keepClearOf">What else is shown over the map where windows can be.</param>
    public InfoWindows(FarmSimulation simulation, PlayerOrders orders, SpotOrders spotOrders, Selection selection, Planning planning, VehicleMenu menu, OrderDrag drag, HeightField heights, MachineModels models, IReadOnlyList<Control> keepClearOf)
    {
        _simulation = simulation;
        _orders = orders;
        _spotOrders = spotOrders;
        _selection = selection;
        _planning = planning;
        _menu = menu;
        _drag = drag;
        _heights = heights;
        _models = models;
        _keepClearOf = keepClearOf;
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += FitAll;
    }

    /// <summary>What a window at the top leaves is for the card of the selected machine, which the planning view doesn't have.</summary>
    private float MostHeightPx => Math.Max(0, Size.Y - 2 * HudTheme.Gap - (_planning.IsOpen ? 0 : SelectionCard.HeightPx + HudTheme.Gap));

    public InfoWindow? Front => _open.Count > 0 ? _open[^1].Window : null;

    /// <summary>The <see cref="FarmyardArea"/> or <see cref="FieldPixels"/> the front window is about, or null if it is about a machine.</summary>
    public object? FrontPlace => _open is [.., (FarmyardArea or FieldPixels, _) front] ? front.Subject : null;

    public InfoWindow Open(Vehicle vehicle) => Open(vehicle, () => new VehicleWindow(vehicle, _simulation, _orders, _spotOrders, _planning, _models, _drag));

    public InfoWindow Open(FarmImplement implement) => Open(implement, () => new ImplementWindow(implement, _simulation, _orders));

    public InfoWindow Open(FieldPixels field) => Open(field, () => new FieldWindow(field, _simulation, _orders, _heights, _drag));

    public InfoWindow Open(FarmyardArea farmyard) => Open(farmyard, () => new FarmyardWindow(farmyard, _simulation, _orders, _models, this, _selection, _menu, _drag));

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

    /// <summary>Closes the windows that aren't pinned, and the pinned ones too the second time in quick succession.</summary>
    public void Escape()
    {
        var nowMs = Godot.Time.GetTicksMsec();
        var isSecond = nowMs - _escapedAtMs < DoublePressMs;
        _escapedAtMs = nowMs;
        Close(w => isSecond || !w.IsPinned);
    }

    public override void _Process(double delta)
    {
        PlaceNew();
        _untilRefresh -= delta;
        if (_untilRefresh > 0) return;
        _untilRefresh = RefreshSeconds;
        foreach (var (_, window) in _open) window.Refresh();
    }

    private InfoWindow Open(object subject, Func<InfoWindow> create)
    {
        if (_open.Exists(w => w.Subject == subject))
        {
            BringToFront(subject);
            return _open[^1].Window;
        }
        Close(w => !w.IsPinned);
        var window = create();
        window.MostHeightPx = MostHeightPx;
        window.Closed += () => Close(w => w == window);
        window.Pressed += () => BringToFront(subject);
        // Laid out but not seen until it has its place.
        window.Modulate = Colors.Transparent;
        AddChild(window);
        _open.Add((subject, window));
        _toPlace.Add(window);
        return window;
    }

    private void FitAll()
    {
        foreach (var (_, window) in _open)
        {
            window.FollowEdge(Size.X - _widthPx);
            window.MostHeightPx = MostHeightPx;
        }
        _widthPx = Size.X;
    }

    private void PlaceNew()
    {
        while (_toPlace is [var window, ..])
        {
            var taken = _keepClearOf.Where(c => c.IsVisibleInTree())
                .Concat(_open.Select(w => w.Window).Where(w => !_toPlace.Contains(w)))
                .Select(c => c.GetGlobalRect() with { Position = c.GlobalPosition - GlobalPosition }).ToList();
            window.Position = WindowPlacement.Find(Size.X, window.Size, taken);
            window.Modulate = Colors.White;
            _toPlace.RemoveAt(0);
        }
    }

    private void Close(Predicate<InfoWindow> which)
    {
        foreach (var (_, window) in _open)
            if (which(window)) window.QueueFree();
        _toPlace.RemoveAll(which);
        _open.RemoveAll(w => which(w.Window));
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
