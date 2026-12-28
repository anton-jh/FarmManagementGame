using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// Dragging a vehicle or an implement with the left mouse button, from wherever it is shown to whatever it can do
/// something at. If it can do several things there, a menu asks. With Shift held, the order comes after the other
/// direct ones and the machine stays in hand for the next place. With Ctrl held, a vehicle takes off everything else
/// before it attaches something. Esc puts it back.
/// </summary>
public sealed partial class MachineDrag : Control
{
    private static readonly Vector2 TagOffset = new(18, 14);

    private readonly MachineOrders _orders;
    private readonly Func<Vector2, IEnumerable<object>> _targetsAt;
    private readonly Func<Vector2, (double X, double Y)?> _spotAt;
    private readonly PanelContainer _tag = new() { ThemeTypeVariation = HudTheme.Tag, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
    private readonly Label _name = new() { ThemeTypeVariation = HudTheme.Heading };
    private readonly Label _what = new();

    /// <summary>What was pressed, and where.</summary>
    private (object Machine, Vector2 At)? _pressed;

    /// <param name="targetsAt">What is at a screen position, from the front to the back.</param>
    /// <param name="spotAt">The spot on the map at a screen position, in map pixels, or null if something covers the map there.</param>
    public MachineDrag(MachineOrders orders, Func<Vector2, IEnumerable<object>> targetsAt, Func<Vector2, (double X, double Y)?> spotAt)
    {
        (_orders, _targetsAt, _spotAt) = (orders, targetsAt, spotAt);
        MouseFilter = MouseFilterEnum.Ignore;
        var lines = new VBoxContainer();
        lines.AddThemeConstantOverride("separation", 0);
        lines.AddChild(_name);
        lines.AddChild(_what);
        _tag.AddChild(lines);
        AddChild(_tag);
    }

    /// <summary>The <see cref="Vehicle"/> or <see cref="FarmImplement"/> in hand, if any.</summary>
    public object? InHand { get; private set; }

    /// <summary>What it is over and can do something at, if anything.</summary>
    public object? Target { get; private set; }

    /// <summary>Whether the left button was used for a drag since it was last pressed, so letting go isn't a click.</summary>
    public bool WasDragged { get; private set; }

    /// <summary>Call when the left button is pressed on a machine. It becomes a drag once the mouse has moved.</summary>
    public void Press(object machine, Vector2 at)
    {
        if (InHand is null) _pressed = (machine, at);
    }

    public override void _Input(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion when _pressed is var (machine, from) && from.DistanceTo(motion.Position) >= HudTheme.DragStartPx:
                (InHand, _pressed, WasDragged) = (machine, null, true);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }:
                if (InHand is null) WasDragged = false;
                else GetViewport().SetInputAsHandled();
                break;
            // What was pressed hears of this too. Otherwise it would stay pressed.
            case InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false } release:
                _pressed = null;
                if (InHand is not { } inHand) break;
                Drop(inHand, release.Position);
                if (!release.ShiftPressed) PutBack();
                break;
            case InputEventKey { Pressed: true, PhysicalKeycode: Key.Escape } when InHand is not null:
                PutBack();
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    public override void _Process(double delta)
    {
        // Between two places, only Shift keeps it in hand.
        if (InHand is not null && !Input.IsMouseButtonPressed(MouseButton.Left) && !Input.IsKeyPressed(Key.Shift)) PutBack();
        _tag.Visible = InHand is not null;
        if (InHand is not { } inHand) return;
        var at = GetViewport().GetMousePosition();
        var (target, items) = Find(inHand, at);
        Target = target;
        _name.Text = NameOf(inHand);
        _what.Visible = target is not null;
        if (target is not null) _what.Text = items.Count == 1 && target is not FieldPixels ? $"{items[0].Text}: {NameOf(target)}" : NameOf(target);
        _tag.ResetSize();
        _tag.Position = (at + TagOffset).Clamp(Vector2.Zero, Size - _tag.Size);
    }

    private void Drop(object machine, Vector2 at)
    {
        var (_, items) = Find(machine, at);
        if (items.Count == 1) items[0].Chosen();
        else if (items.Count > 1) HudMenu.Open(this, at, items);
    }

    private void PutBack() => (InHand, Target) = (null, null);

    /// <summary>The first thing at a position that the machine can do something at. What is in front of it doesn't matter.</summary>
    private (object? Target, IReadOnlyList<HudMenuItem> Items) Find(object machine, Vector2 at)
    {
        var spot = _spotAt(at);
        foreach (var target in _targetsAt(at))
            if (_orders.At(machine, target, spot, Input.IsKeyPressed(Key.Ctrl)) is { Count: > 0 } items) return (target, items);
        return (null, []);
    }

    private static string NameOf(object subject) => subject switch
    {
        Vehicle vehicle => vehicle.Name,
        FarmImplement implement => implement.Implement.Name,
        FarmyardArea farmyard => farmyard.Farmyard.Name,
        FieldPixels field => field.Field.Name,
        _ => throw new ArgumentException($"{subject} has no name.", nameof(subject)),
    };
}
