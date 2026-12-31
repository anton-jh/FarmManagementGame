using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// Dragging a vehicle or an implement with the left mouse button, from wherever it is shown to whatever it can do
/// something at, or a field to another one, to copy its jobs. While planning, also a field or a planned step into a
/// vehicle's row. If several things can be done there, a menu asks. With Ctrl held, an order comes in front of the others, and with Shift behind them. Either way, the
/// machine stays in hand for the next place. While planning, a job just planned with Ctrl held stays in hand for other
/// vehicles' rows. Esc puts it back.
/// </summary>
public sealed partial class OrderDrag : Control
{
    private const float LinePx = 3;

    private static readonly Vector2 TagOffset = new(18, 14);

    private readonly FarmSimulation _simulation;
    private readonly DropOrders _orders;
    private readonly Func<Vector2, IEnumerable<object>> _targetsAt;
    private readonly Func<Vector2, (double X, double Y)?> _spotAt;
    private readonly Func<double, double, Vector2?> _screenAt;
    private readonly PanelContainer _tag = new() { ThemeTypeVariation = HudTheme.Tag, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
    private readonly TextureRect _icon = new() { StretchMode = TextureRect.StretchModeEnum.KeepCentered, Visible = false };
    private readonly Label _name = new() { ThemeTypeVariation = HudTheme.Heading };
    private readonly Label _what = new();

    /// <summary>What was pressed, and where.</summary>
    private (object Subject, Vector2 At)? _pressed;

    private (Vector2 From, Vector2 To)? _line;

    /// <param name="targetsAt">What is at a screen position, from the front to the back.</param>
    /// <param name="spotAt">The spot on the map at a screen position, in map pixels, or null if something covers the map there.</param>
    /// <param name="screenAt">Where on the screen a spot on the map is, in map pixels, or null if it is behind the view.</param>
    public OrderDrag(FarmSimulation simulation, DropOrders orders, Func<Vector2, IEnumerable<object>> targetsAt, Func<Vector2, (double X, double Y)?> spotAt, Func<double, double, Vector2?> screenAt)
    {
        (_simulation, _orders, _targetsAt, _spotAt, _screenAt) = (simulation, orders, targetsAt, spotAt, screenAt);
        MouseFilter = MouseFilterEnum.Ignore;
        var lines = new VBoxContainer();
        lines.AddThemeConstantOverride("separation", 0);
        lines.AddChild(_name);
        lines.AddChild(_what);
        var parts = new HBoxContainer();
        parts.AddChild(_icon);
        parts.AddChild(lines);
        _tag.AddChild(parts);
        AddChild(_tag);
    }

    /// <summary>The <see cref="Vehicle"/>, <see cref="PlanSpot"/> of a vehicle to be sent later, <see cref="FarmImplement"/>, <see cref="GrabbedField"/>, <see cref="GrabbedJob"/> or <see cref="PlannedStep"/> in hand, if any.</summary>
    public object? InHand { get; private set; }

    /// <summary>What it is over and can do something at, if anything.</summary>
    public object? Target { get; private set; }

    /// <summary>When it would do that, if there is anything.</summary>
    public OrderTiming? Timing { get; private set; }

    /// <summary>Whether the left button was used for a drag since it was last pressed, so letting go isn't a click.</summary>
    public bool WasDragged { get; private set; }

    /// <summary>Whether it stays in hand while the left button isn't held.</summary>
    private bool IsKept => InHand switch
    {
        GrabbedJob job => job.IsOpen && Input.IsKeyPressed(Key.Ctrl),
        Vehicle or FarmImplement => OrderMark.ByKeys != OrderTiming.Replace,
        _ => Input.IsKeyPressed(Key.Shift),
    };

    /// <summary>Call when the left button is pressed on something that can be dragged. It becomes a drag once the mouse has moved.</summary>
    public void Press(object subject, Vector2 at)
    {
        if (InHand is null) _pressed = (subject, at);
    }

    /// <summary>Call when the press turns out to be for something else, so it doesn't become a drag.</summary>
    public void ForgetPress() => _pressed = null;

    public override void _Input(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion when _pressed is var (subject, from) && from.DistanceTo(motion.Position) >= HudTheme.DragStartPx:
                (InHand, _pressed, WasDragged) = (subject, null, true);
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
                if (!IsKept) PutBack();
                break;
            case InputEventKey { Pressed: true, PhysicalKeycode: Key.Escape } when InHand is not null:
                PutBack();
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (InHand is not null && !Input.IsMouseButtonPressed(MouseButton.Left) && !IsKept) PutBack();
        _tag.Visible = InHand is not null;
        UpdateLine();
        if (InHand is not { } inHand) return;
        var at = GetViewport().GetMousePosition();
        var (target, choices) = Find(inHand, at);
        Target = target;
        ShowTiming(choices.Timing);
        _name.Text = NameOf(inHand);
        _what.Visible = target is not null;
        if (target is not null) _what.Text = choices.Asks ?? (choices.Possible is [var only] && target is not (FieldPixels or PlanSpot) ? $"{only.Text}: {NameOf(target)}" : NameOf(target));
        _tag.ResetSize();
        _tag.Position = (at + TagOffset).Clamp(Vector2.Zero, Size - _tag.Size);
    }

    public override void _Draw()
    {
        if (_line is not var (from, to)) return;
        DrawLine(from, to, HudTheme.Surface, LinePx + HudTheme.OnMapEdgePx, true);
        DrawLine(from, to, Timing is { } timing ? OrderMark.Colour(timing) : HudTheme.Light, LinePx, true);
        DrawCircle(from, LinePx + HudTheme.OnMapEdgePx, HudTheme.Light, antialiased: true);
    }

    /// <summary>From where a field was picked up to the pointer, while that is over the map.</summary>
    private void UpdateLine()
    {
        var to = GetViewport().GetMousePosition();
        (Vector2, Vector2)? line = InHand is GrabbedField field && _spotAt(to) is not null && _screenAt(field.XPx, field.YPx) is { } from ? (from, to) : null;
        if (line == _line) return;
        _line = line;
        QueueRedraw();
    }

    /// <summary>Does what can be done with something at a screen position, as if it were dragged there. If that is several things, a menu asks.</summary>
    public void Drop(object inHand, Vector2 at)
    {
        var spot = _spotAt(at);
        var (target, choices) = Find(inHand, at);
        if (choices is { Asks: null, Possible: [var only] }) Choose(only);
        else if (target is not null) OrderMenu.Open(this, at, () => _orders.At(inHand, target, spot), Choose);
    }

    private void Choose(OrderOption option)
    {
        option.Chosen();
        // The clicks that follow are drops, not clicks on what is there.
        if (Input.IsKeyPressed(Key.Ctrl) && option.Job?.Invoke() is { } job) (InHand, WasDragged) = (job, true);
    }

    private void ShowTiming(OrderTiming? timing)
    {
        if (timing == Timing) return;
        Timing = timing;
        QueueRedraw();
        _tag.ThemeTypeVariation = timing is { } shown ? HudTheme.TagOf(shown) : HudTheme.Tag;
        _icon.Texture = timing is { } at ? OrderMark.Icon(at, this) : null;
        _icon.Visible = timing is not null;
    }

    private void PutBack()
    {
        (InHand, Target) = (null, null);
        ShowTiming(null);
    }

    /// <summary>The first thing at a position where something can be done with it. What is in front of it doesn't matter.</summary>
    private (object? Target, OrderChoices Choices) Find(object inHand, Vector2 at)
    {
        var spot = _spotAt(at);
        foreach (var target in _targetsAt(at))
            if (_orders.At(inHand, target, spot) is { Possible.Count: > 0 } choices) return (target, choices);
        return (null, OrderChoices.None);
    }

    private string NameOf(object subject) => subject switch
    {
        Vehicle vehicle => vehicle.Name,
        FarmImplement implement => implement.Implement.Name,
        FarmyardArea farmyard => farmyard.Farmyard.Name,
        FieldPixels field => field.Field.Name,
        GrabbedField grabbed => grabbed.Field.Pixels.Field.Name,
        GrabbedJob grabbed => HudText.Name(grabbed.Role, grabbed.Job, _simulation),
        PlannedStep planned => HudText.Name(planned.Step, _simulation),
        PlanSpot { WaitUntilMs: { } untilMs } spot => $"{spot.Vehicle.Name}, not before {HudText.When(_simulation.DateAt(untilMs), _simulation.DateAt(_simulation.NowMs))}",
        PlanSpot { Before: { } step } spot => $"{spot.Vehicle.Name}, before {HudText.Name(step, _simulation)}",
        PlanSpot spot => $"{spot.Vehicle.Name}, at the end",
        _ => throw new ArgumentException($"{subject} has no name.", nameof(subject)),
    };
}
