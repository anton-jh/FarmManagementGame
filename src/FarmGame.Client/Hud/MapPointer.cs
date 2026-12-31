using FarmGame.Client.Camera;
using FarmGame.Client.Vehicles;
using FarmGame.Client.Orders;
using FarmGame.Client.Overlays;
using FarmGame.Client.Terrain;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// The mouse buttons on the map. A click selects the vehicle or implement under it, or opens the window of the farmyard
/// or field, and a double click opens the window of a machine. What a click is on is marked. Holding the button while an
/// overlay is on opens a round window onto the real ground. Vehicles, implements and fields can be dragged. A right
/// click on a vehicle opens its menu, and anywhere else it sends the selected vehicle there; dragging with that button moves the map.
/// </summary>
public sealed partial class MapPointer : Control
{
    private const double HoldSeconds = 0.18;
    private const float LensShareOfHeight = 0.14f;
    private const float RingWidthPx = 2;

    private readonly FarmSimulation _simulation;
    private readonly FieldLayer _fields;
    private readonly OverlayChoice _overlay;
    private readonly MapSurface _surface;
    private readonly MapCamera _camera;
    private readonly VehicleView _vehicles;
    private readonly MapLabels _labels;
    private readonly InfoWindows _windows;
    private readonly Selection _selection;
    private readonly Planning _planning;
    private readonly VehicleMenu _menu;
    private readonly OrderDrag _drag;
    private double? _heldSeconds;
    private bool _isMachinePressed;

    /// <summary>Whether the left button was pressed for the second time of a double click.</summary>
    private bool _isDoubleClick;

    /// <summary>Where the right button was pressed, until that becomes a drag.</summary>
    private Vector2? _rightPressedAt;

    private Vector3 _drawnLens;

    public MapPointer(
        FarmSimulation simulation, FieldLayer fields, OverlayChoice overlay, MapSurface surface, MapCamera camera, VehicleView vehicles, MapLabels labels, InfoWindows windows,
        Selection selection, Planning planning, VehicleMenu menu, OrderDrag drag)
    {
        _simulation = simulation;
        _fields = fields;
        _overlay = overlay;
        _surface = surface;
        _camera = camera;
        _vehicles = vehicles;
        _labels = labels;
        _windows = windows;
        _selection = selection;
        _planning = planning;
        _menu = menu;
        _drag = drag;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Keeps the round window open here, for development pictures.</summary>
    public Vector2? PinnedLens { get; init; }

    /// <summary>Marks what is here instead of what is under the pointer, for development pictures.</summary>
    public Vector2? PinnedHover { get; init; }

    /// <summary>What a click would be on now, or what the machine in hand is over: a <see cref="Vehicle"/>, <see cref="FarmImplement"/>, <see cref="FarmyardArea"/> or <see cref="FieldPixels"/>, or null for nothing.</summary>
    public object? Hovered { get; private set; }

    /// <summary>When an order given by dropping what is in hand takes effect, if it is over something.</summary>
    public OrderTiming? DropTiming => _drag.Timing;

    /// <summary>The round window's centre and radius in screen pixels; radius 0 while it is closed.</summary>
    public Vector3 Lens
    {
        get
        {
            if (_overlay.Shown == Overlay.None || _isMachinePressed || _drag.InHand is not null) return Vector3.Zero;
            var at = PinnedLens ?? (_heldSeconds >= HoldSeconds ? GetViewport().GetMousePosition() : null);
            return at is { } centre ? new Vector3(centre.X, centre.Y, Size.Y * LensShareOfHeight) : Vector3.Zero;
        }
    }

    /// <summary>Call each frame once the camera and vehicles are in place.</summary>
    public void UpdateHovered() => Hovered = _drag.InHand switch
    {
        GrabbedField grabbed => _drag.Target as FieldPixels ?? grabbed.Field.Pixels,
        GrabbedJob grabbed => grabbed.Job.Field.Pixels,
        not null => _drag.Target is PlanSpot ? null : _drag.Target,
        null => (PinnedHover ?? PointerOnMap()) is { } at ? TargetAt(at) : null,
    };

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } right:
                if (right.Pressed) _rightPressedAt = right.Position;
                else if (_rightPressedAt is not null && _drag.InHand is null) RightClick(right.Position);
                if (!right.Pressed) _rightPressedAt = null;
                return;
            case InputEventMouseMotion motion when _rightPressedAt is { } from && from.DistanceTo(motion.Position) >= HudTheme.DragStartPx:
                _rightPressedAt = null;
                return;
        }
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left } button) return;
        if (button.Pressed)
        {
            _heldSeconds = 0;
            _isDoubleClick = button.DoubleClick;
            var target = TargetAt(button.Position);
            _isMachinePressed = target is Vehicle or FarmImplement;
            if (_isMachinePressed) _drag.Press(target!, button.Position);
            else if (target is FieldPixels pixels && _simulation.Field(pixels.Field.Id)! is var field && (_planning.IsOpen || JobCopy.IsPossibleFrom(_simulation, field)) && MapPixelAt(button.Position) is var (x, y))
                _drag.Press(new GrabbedField(field, x, y), button.Position);
        }
        else if (_heldSeconds is { } held)
        {
            if (!_drag.WasDragged && (_overlay.Shown == Overlay.None || _isMachinePressed || held < HoldSeconds)) Click(button.Position);
            _heldSeconds = null;
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        // Letting go over a panel doesn't reach the map.
        if (_heldSeconds is not null) _heldSeconds = Input.IsMouseButtonPressed(MouseButton.Left) ? _heldSeconds + delta : null;
        // Holding still opens the round window instead of picking up the field.
        if (_heldSeconds >= HoldSeconds && Lens.Z > 0) _drag.ForgetPress();
        if (Lens == _drawnLens) return;
        _drawnLens = Lens;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_drawnLens.Z > 0)
            DrawArc(new Vector2(_drawnLens.X, _drawnLens.Y), _drawnLens.Z, 0, Mathf.Tau, 96, HudTheme.Light, RingWidthPx, true);
    }

    private void Click(Vector2 at)
    {
        switch (TargetAt(at))
        {
            case Vehicle vehicle:
                _selection.Select(vehicle);
                if (_isDoubleClick) _windows.Open(vehicle);
                break;
            case FarmImplement implement:
                _selection.Select(implement);
                if (_isDoubleClick) _windows.Open(implement);
                break;
            case FarmyardArea farmyard:
                _windows.Open(farmyard);
                break;
            case FieldPixels field:
                _windows.Open(field);
                break;
            default:
                _selection.Clear();
                break;
        }
    }

    private void RightClick(Vector2 at)
    {
        if (TargetAt(at) is Vehicle vehicle) _menu.Open(vehicle, at);
        else if (ToSend is { } toSend) _drag.Drop(toSend, at);
    }

    /// <summary>The vehicle that a right click sends, as it would be in hand: while planning, for the end of its queue.</summary>
    private object? ToSend => _planning.IsOpen && _selection.Vehicle is { } planned ? new PlanSpot(planned, null) : _selection.Vehicle;

    /// <summary>What a click is on at a screen position.</summary>
    private object? TargetAt(Vector2 at) => TargetsAt(at).FirstOrDefault();

    /// <summary>Everything on the map at a screen position, from the front to the back.</summary>
    public IEnumerable<object> TargetsAt(Vector2 at) => new[] { _labels.At(at), _vehicles.At(_camera, at), FarmyardUnder(at), FieldUnder(at) }.OfType<object>();

    /// <summary>Where the pointer is, or null while it is over the interface or used for something other than selecting.</summary>
    private Vector2? PointerOnMap()
    {
        if (Lens.Z > 0 || Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsMouseButtonPressed(MouseButton.Middle)) return null;
        // An open menu is a window with the focus, and the next click only closes it.
        if (Window.GetFocusedWindow() != GetWindow() || GetViewport().GuiGetHoveredControl() is not null) return null;
        var at = GetViewport().GetMousePosition();
        return GetRect().HasPoint(at) ? at : null;
    }

    /// <summary>The spot on the map at a screen position, in map pixels.</summary>
    public (double X, double Y)? MapPixelAt(Vector2 at) => _camera.MapPointAt(at) is { } ground ? (ground.X / _surface.MetresPerPixel, ground.Z / _surface.MetresPerPixel) : null;

    /// <summary>Where on the screen a spot on the map is, in map pixels, or null if it is behind the camera.</summary>
    public Vector2? ScreenAt(double xPx, double yPx) => _surface.At(xPx, yPx) is var at && !_camera.IsPositionBehind(at) ? _camera.UnprojectPosition(at) : null;

    private FarmyardArea? FarmyardUnder(Vector2 at) => MapPixelAt(at) is var (x, y) ? _simulation.FarmyardAt(x, y) : null;

    private FieldPixels? FieldUnder(Vector2 at) => _surface.PixelAt(_camera.MapPointAt(at)) is var (x, y) ? _fields.FieldAt(x, y) : null;
}
