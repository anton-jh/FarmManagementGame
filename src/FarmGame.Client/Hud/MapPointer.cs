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
/// The mouse buttons on the map. A click opens the window of the vehicle, implement, farmyard or field under it, or
/// uses the field for a vehicle's queue while fields are being picked. What a click would select is marked. Holding the button
/// while an overlay is on opens a round window onto the real ground. A right click on a vehicle opens its menu; dragging with that
/// button moves the map.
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
    private readonly PlayerOrders _orders;
    private readonly FieldPicking _picking;
    private readonly VehicleMenu _menu;
    private double? _heldSeconds;

    /// <summary>Where the right button was pressed, until that becomes a drag.</summary>
    private Vector2? _rightPressedAt;

    private Vector3 _drawnLens;

    public MapPointer(
        FarmSimulation simulation, FieldLayer fields, OverlayChoice overlay, MapSurface surface, MapCamera camera, VehicleView vehicles, MapLabels labels, InfoWindows windows, PlayerOrders orders,
        FieldPicking picking, VehicleMenu menu)
    {
        _simulation = simulation;
        _fields = fields;
        _overlay = overlay;
        _surface = surface;
        _camera = camera;
        _vehicles = vehicles;
        _labels = labels;
        _windows = windows;
        _orders = orders;
        _picking = picking;
        _menu = menu;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Keeps the round window open here, for development pictures.</summary>
    public Vector2? PinnedLens { get; init; }

    /// <summary>Marks what is here instead of what is under the pointer, for development pictures.</summary>
    public Vector2? PinnedHover { get; init; }

    /// <summary>What a click would select now: a <see cref="Vehicle"/>, <see cref="FarmImplement"/>, <see cref="FarmyardArea"/> or <see cref="FieldPixels"/>, or null for nothing.</summary>
    public object? Hovered { get; private set; }

    /// <summary>The round window's centre and radius in screen pixels; radius 0 while it is closed.</summary>
    public Vector3 Lens
    {
        get
        {
            if (_overlay.Shown == Overlay.None) return Vector3.Zero;
            var at = PinnedLens ?? (_heldSeconds >= HoldSeconds ? GetViewport().GetMousePosition() : null);
            return at is { } centre ? new Vector3(centre.X, centre.Y, Size.Y * LensShareOfHeight) : Vector3.Zero;
        }
    }

    /// <summary>Call each frame once the camera and vehicles are in place.</summary>
    public void UpdateHovered() => Hovered = (PinnedHover ?? PointerOnMap()) is { } at ? TargetAt(at) : null;

    public override void _UnhandledInput(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Right } right:
                if (right.Pressed) _rightPressedAt = right.Position;
                else if (_rightPressedAt is not null && TargetAt(right.Position) is Vehicle vehicle) _menu.Open(vehicle, right.Position);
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
        }
        else if (_heldSeconds is { } held)
        {
            if (_overlay.Shown == Overlay.None || held < HoldSeconds) Click(button.Position);
            _heldSeconds = null;
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _Process(double delta)
    {
        // Letting go over a panel doesn't reach the map.
        if (_heldSeconds is not null) _heldSeconds = Input.IsMouseButtonPressed(MouseButton.Left) ? _heldSeconds + delta : null;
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
        if (_picking.Current is var (picksFor, purpose))
        {
            if (TargetAt(at) is not FieldPixels picked) return;
            var field = _simulation.Field(picked.Field.Id)!;
            switch (purpose)
            {
                case PickPurpose.Work:
                    AddWork(picksFor, field, at);
                    break;
                case PickPurpose.Wait:
                    AddForJob(field, at, "wait for", job => new AddWaitForJob(picksFor.Id, picked.Field.Id, job));
                    break;
                case PickPurpose.Support:
                    AddForJob(field, at, "support", job => new AddSupportJob(picksFor.Id, picked.Field.Id, job));
                    break;
                case PickPurpose.Drive when MapPixelAt(at) is var (x, y):
                    _picking.Stop();
                    _orders.Give(new AddDriveToSpot(picksFor.Id, picked.Field.Id, x, y));
                    break;
                case PickPurpose.Leave leave when MapPixelAt(at) is var (x, y):
                    _picking.Stop();
                    _orders.Give(new AddLeaveImplement(picksFor.Id, leave.Implement, picked.Field.Id, x, y));
                    break;
            }
            return;
        }
        switch (TargetAt(at))
        {
            case Vehicle vehicle:
                _windows.Open(vehicle, at);
                break;
            case FarmImplement implement:
                _windows.Open(implement, at);
                break;
            case FarmyardArea farmyard:
                _windows.Open(farmyard, at);
                break;
            case FieldPixels field:
                _windows.Open(field, at);
                break;
        }
    }

    /// <summary>What a click selects at a screen position. While fields are being picked, that is only fields.</summary>
    private object? TargetAt(Vector2 at) => _picking.Current is null ? _labels.At(at) ?? _vehicles.At(_camera, at) ?? (object?)FarmyardUnder(at) ?? FieldUnder(at) : FieldUnder(at);

    /// <summary>Where the pointer is, or null while it is over the interface or used for something other than selecting.</summary>
    private Vector2? PointerOnMap()
    {
        if (Lens.Z > 0 || Input.IsMouseButtonPressed(MouseButton.Right) || Input.IsMouseButtonPressed(MouseButton.Middle)) return null;
        // An open menu is a window with the focus, and the next click only closes it.
        if (Window.GetFocusedWindow() != GetWindow() || GetViewport().GuiGetHoveredControl() is not null) return null;
        var at = GetViewport().GetMousePosition();
        return GetRect().HasPoint(at) ? at : null;
    }

    /// <summary>On a field that has jobs, the player chooses between joining one and a new job that follows the last or waits.</summary>
    private void AddWork(Vehicle vehicle, FarmField field, Vector2 at)
    {
        var id = field.Pixels.Field.Id;
        void Add(JobStart start) => _orders.Give(new AddJob(vehicle.Id, id, start));
        if (field.Jobs.Count == 0)
        {
            Add(JobStart.AfterEarlier);
            return;
        }
        HudMenu.Open(this, at,
        [
            .. field.Jobs.Select(job => new HudMenuItem($"Join {HudText.JobName(job, _simulation)}", () => _orders.Give(new JoinJob(vehicle.Id, id, job.Id)))),
            new HudMenuItem($"New job, follows job {field.Jobs.Count}", () => Add(JobStart.Following)),
            new HudMenuItem(field.Jobs.Count == 1 ? "New job when that is done" : "New job when those are done", () => Add(JobStart.AfterEarlier)),
        ]);
    }

    /// <summary>One job is enough, so this ends the picking.</summary>
    private void AddForJob(FarmField field, Vector2 at, string verb, Func<JobId, Command> commandFor)
    {
        void Add(JobId job)
        {
            _picking.Stop();
            _orders.Give(commandFor(job));
        }
        switch (field.Jobs)
        {
            case []:
                _picking.Refuse($"{field.Pixels.Field.Name} has no job to {verb}.");
                break;
            case [var only]:
                Add(only.Id);
                break;
            default:
                HudMenu.Open(this, at, field.Jobs.Select(job => new HudMenuItem($"{char.ToUpperInvariant(verb[0])}{verb[1..]} {HudText.JobName(job, _simulation)}", () => Add(job.Id))).ToList());
                break;
        }
    }

    private (double X, double Y)? MapPixelAt(Vector2 at) => _camera.MapPointAt(at) is { } ground ? (ground.X / _surface.MetresPerPixel, ground.Z / _surface.MetresPerPixel) : null;

    private FarmyardArea? FarmyardUnder(Vector2 at) => MapPixelAt(at) is var (x, y) ? _simulation.FarmyardAt(x, y) : null;

    private FieldPixels? FieldUnder(Vector2 at) => _surface.PixelAt(_camera.MapPointAt(at)) is var (x, y) ? _fields.FieldAt(x, y) : null;
}
