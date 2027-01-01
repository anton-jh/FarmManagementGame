using FarmGame.Client.Camera;
using FarmGame.Client.Vehicles;
using FarmGame.Client.Orders;
using FarmGame.Client.Overlays;
using FarmGame.Client.Terrain;
using FarmGame.Client.Time;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Everything drawn over the map, and the keys for it.</summary>
public sealed partial class HudView : CanvasLayer
{
    private readonly FarmSimulation _simulation;
    private readonly GameClock _clock;
    private readonly OverlayChoice _overlay;
    private readonly MapCamera _camera;
    private readonly Action _openMenu;
    private readonly BottomPanel _bottom;
    private readonly PlanView _plan;
    private readonly OrderDrag _drag;
    private readonly SpotOrders _spotOrders;
    private readonly FarmyardOrders _farmyardOrders;
    private readonly Planning _planning;

    /// <summary>Holds everything, dialogs too, as it has the theme.</summary>
    private readonly Control _root = new() { Theme = HudTheme.Create(), MouseFilter = Control.MouseFilterEnum.Ignore };

    /// <summary>What covers the map apart from the windows and the bottom panel. Nothing can be dropped through it.</summary>
    private readonly Control[] _covers;

    /// <param name="openMenu">Opens the menu for saving and leaving the farm.</param>
    public HudView(
        FarmSimulation simulation, PlayerOrders orders, GameClock clock, OverlayChoice overlay, HeightScale heightScale, GroundTiles tiles, MapCamera camera, VehicleView vehicles, MapSurface surface, FieldLayer fields, IReadOnlyList<PixelPoint> fieldMiddles, Action openMenu, Vector2? pinnedLens, Vector2? pinnedHover)
    {
        _simulation = simulation;
        _clock = clock;
        _overlay = overlay;
        _camera = camera;
        _openMenu = openMenu;
        _planning = new Planning(Selection);

        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);

        var legend = new OverlayWindow(overlay, heightScale);
        var readout = new DebugReadout(clock, tiles, camera) { Position = Vector2.One * HudTheme.Gap };
        _spotOrders = new SpotOrders(simulation, orders);
        _farmyardOrders = new FarmyardOrders(_spotOrders);
        var copyOrders = new CopyOrders(simulation, orders) { MouseFilter = Control.MouseFilterEnum.Ignore };
        var dropOrders = new DropOrders(simulation, orders, _spotOrders, _farmyardOrders, new JobChoices(simulation, _spotOrders), copyOrders);
        _drag = new OrderDrag(simulation, dropOrders, TargetsAt, SpotAt, ScreenAt);
        var menu = new VehicleMenu(simulation, orders, _spotOrders, _farmyardOrders) { MouseFilter = Control.MouseFilterEnum.Ignore };
        Windows = new InfoWindows(simulation, orders, _spotOrders, Selection, _planning, menu, _drag, surface.Heights, vehicles.Models, [legend, readout]);
        Labels = new MapLabels(simulation, vehicles, Windows, Selection, orders, surface, fields, fieldMiddles);
        Pointer = new MapPointer(simulation, fields, overlay, surface, camera, vehicles, Labels, Windows, Selection, _planning, menu, _drag) { PinnedLens = pinnedLens, PinnedHover = pinnedHover };
        AddLayer(_root, Pointer);
        AddLayer(_root, Labels);

        // The windows and the legend get what the bottom panel leaves, whatever its height.
        var stack = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        stack.AddThemeConstantOverride("separation", 0);
        AddLayer(_root, stack);
        var aboveBottom = new Control { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        stack.AddChild(aboveBottom);
        var card = new SelectionCard(simulation, orders, Selection, _planning, Windows);
        _covers = [legend, card];
        AddInCorner(aboveBottom, card, Control.SizeFlags.ShrinkEnd);
        AddLayer(aboveBottom, Windows);
        AddInCorner(aboveBottom, legend, Control.SizeFlags.ShrinkBegin);
        _plan = new PlanView(simulation, _planning, new Timeline(simulation, orders, Windows, Selection, menu, _drag, _planning, clock), new PlanPanel(simulation, orders, _planning, vehicles.Models, fields));
        _bottom = new BottomPanel(simulation, clock, overlay, _plan, _planning, openMenu, () => SkipDialog.Open(_root, simulation, clock));
        stack.AddChild(_bottom);

        var top = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        top.SetAnchorsPreset(Control.LayoutPreset.TopWide);
        top.OffsetTop = HudTheme.Gap;
        top.AddChild(new Notice(simulation, orders, clock));
        _root.AddChild(top);

        _root.AddChild(readout);
        _root.AddChild(menu);
        _root.AddChild(_spotOrders);
        _root.AddChild(copyOrders);
        AddLayer(_root, _drag);

        clock.SkipEnded += SelectCause;
    }

    public Selection Selection { get; } = new();

    public InfoWindows Windows { get; }

    public MapPointer Pointer { get; }

    private MapLabels Labels { get; }

    /// <summary>Call each frame once the camera and vehicles are in place.</summary>
    public void ShowLabels(double realSeconds) => Labels.Show(_camera, _bottom.GlobalPosition.Y, Pointer.Hovered, Pointer.DropTiming, _clock.CurrentSpeed, (float)realSeconds);

    /// <summary>Selects the vehicle that a skip has stopped for.</summary>
    private void SelectCause(SkipEnd end)
    {
        var causes = end.Alerts.Select(a => a.Vehicle).Concat(end.EndlessWaits.Select(w => w.Vehicle)).ToList();
        if (causes.Count > 0) Selection.Select(_simulation.Vehicles.First(v => v.Id == causes[0]));
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        if (key.PhysicalKeycode == Key.Space) _clock.TogglePause();
        else if (key.PhysicalKeycode is >= Key.Key1 and <= Key.Key4) _clock.Speed = GameClock.Speeds[(int)(key.PhysicalKeycode - Key.Key0)];
        else if (key.PhysicalKeycode == Key.T) SkipDialog.Open(_root, _simulation, _clock);
        else if (key.PhysicalKeycode == Key.Home && Selection.Vehicle is { } vehicle) _farmyardOrders.GoTo(_spotOrders.Direct(vehicle));
        else if (key.PhysicalKeycode == Key.P) _planning.IsOpen = !_planning.IsOpen;
        else if (key.PhysicalKeycode == Key.Tab) _overlay.Shown = (Overlay)(((int)_overlay.Shown + 1) % Enum.GetValues<Overlay>().Length);
        else if (key.PhysicalKeycode != Key.Escape) return;
        else if (_clock.Skip is not null) _clock.Speed = 0;
        else if (Windows.Front is null && Selection.Machine is null) _openMenu();
        else
        {
            Windows.Escape();
            Selection.Clear();
        }
        GetViewport().SetInputAsHandled();
    }

    /// <summary>What something can be dragged to at a screen position, from the front to the back.</summary>
    private IEnumerable<object> TargetsAt(Vector2 screen) =>
        Windows.TargetsAt(screen) ?? (IsOnMap(screen) ? Pointer.TargetsAt(screen) : _plan.Visible && _plan.Timeline.TargetAt(screen) is { } target ? [target] : []);

    private (double X, double Y)? SpotAt(Vector2 screen) => Windows.TargetsAt(screen) is null && IsOnMap(screen) ? Pointer.MapPixelAt(screen) : null;

    private Vector2? ScreenAt(double xPx, double yPx) => Pointer.ScreenAt(xPx, yPx);

    private bool IsOnMap(Vector2 screen) => screen.Y < _bottom.GlobalPosition.Y && !Array.Exists(_covers, c => c.IsVisibleInTree() && c.GetGlobalRect().HasPoint(screen));

    /// <param name="side">At the start for the bottom left corner, and at the end for the bottom right one.</param>
    private static void AddInCorner(Control to, Control part, Control.SizeFlags side)
    {
        (part.SizeFlagsHorizontal, part.SizeFlagsVertical) = (side, Control.SizeFlags.ShrinkEnd);
        var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        foreach (var edge in new[] { "left", "right", "bottom" }) margin.AddThemeConstantOverride($"margin_{edge}", HudTheme.Gap);
        margin.AddChild(part);
        AddLayer(to, margin);
    }

    private static void AddLayer(Control to, Control layer)
    {
        layer.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        to.AddChild(layer);
    }
}
