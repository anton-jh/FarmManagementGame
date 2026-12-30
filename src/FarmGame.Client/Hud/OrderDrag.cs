using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// Dragging a vehicle or an implement with the left mouse button, from wherever it is shown to whatever it can do
/// something at. While planning, also a field or a planned step into a vehicle's row. If several things can be done
/// there, a menu asks. With Ctrl held, an order comes in front of the others, and with Shift behind them. Either way, the
/// machine stays in hand for the next place. While planning, a job just planned with Ctrl held stays in hand for other
/// vehicles' rows. The jobs of a field stay in hand until the next click. Esc puts it back.
/// </summary>
public sealed partial class OrderDrag : Control
{
    private static readonly Vector2 TagOffset = new(18, 14);

    private readonly FarmSimulation _simulation;
    private readonly DropOrders _orders;
    private readonly Func<Vector2, IEnumerable<object>> _targetsAt;
    private readonly Func<Vector2, (double X, double Y)?> _spotAt;
    private readonly PanelContainer _tag = new() { ThemeTypeVariation = HudTheme.Tag, MouseFilter = MouseFilterEnum.Ignore, Visible = false };
    private readonly TextureRect _icon = new() { StretchMode = TextureRect.StretchModeEnum.KeepCentered };
    private readonly Label _name = new() { ThemeTypeVariation = HudTheme.Heading };
    private readonly Label _what = new();

    /// <summary>What was pressed, and where.</summary>
    private (object Subject, Vector2 At)? _pressed;

    /// <param name="targetsAt">What is at a screen position, from the front to the back.</param>
    /// <param name="spotAt">The spot on the map at a screen position, in map pixels, or null if something covers the map there.</param>
    public OrderDrag(FarmSimulation simulation, DropOrders orders, Func<Vector2, IEnumerable<object>> targetsAt, Func<Vector2, (double X, double Y)?> spotAt)
    {
        (_simulation, _orders, _targetsAt, _spotAt) = (simulation, orders, targetsAt, spotAt);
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

    /// <summary>The <see cref="Vehicle"/>, <see cref="PlanSpot"/> of a vehicle to be sent later, <see cref="FarmImplement"/>, <see cref="GrabbedField"/>, <see cref="GrabbedFieldJobs"/>, <see cref="GrabbedJob"/> or <see cref="PlannedStep"/> in hand, if any.</summary>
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
        GrabbedFieldJobs => true,
        Vehicle or FarmImplement => OrderMark.ByKeys != OrderTiming.Replace,
        _ => Input.IsKeyPressed(Key.Shift),
    };

    /// <summary>Call when the left button is pressed on something that can be dragged. It becomes a drag once the mouse has moved.</summary>
    public void Press(object subject, Vector2 at)
    {
        if (InHand is null) _pressed = (subject, at);
    }

    /// <summary>Takes something in hand without a drag, until the next click.</summary>
    public void Take(GrabbedFieldJobs jobs) => (InHand, WasDragged) = (jobs, true);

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
                if (inHand is GrabbedFieldJobs || !IsKept) PutBack();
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
        if (InHand is not { } inHand) return;
        var at = GetViewport().GetMousePosition();
        var (target, items) = Find(inHand, at);
        Target = target;
        ShowTiming(items.Count > 0 ? items[0].Timing : null);
        _name.Text = NameOf(inHand);
        _what.Visible = target is not null;
        if (target is not null) _what.Text = items.Count == 1 && target is not (FieldPixels or PlanSpot) ? $"{items[0].Text}: {NameOf(target)}" : NameOf(target);
        _tag.ResetSize();
        _tag.Position = (at + TagOffset).Clamp(Vector2.Zero, Size - _tag.Size);
    }

    /// <summary>Does what can be done with something at a screen position, as if it were dragged there. If that is several things, a menu asks.</summary>
    public void Drop(object inHand, Vector2 at)
    {
        var spot = _spotAt(at);
        var (target, items) = Find(inHand, at);
        if (items.Count == 1) Choose(items[0]);
        else if (items.Count > 1) HudMenu.Open(this, at, () => _orders.At(inHand, target!, spot).Select(i => i with { Chosen = () => Choose(i) }));
    }

    private void Choose(HudMenuItem item)
    {
        item.Chosen();
        // The clicks that follow are drops, not clicks on what is there.
        if (Input.IsKeyPressed(Key.Ctrl) && item.Job?.Invoke() is { } job) (InHand, WasDragged) = (job, true);
    }

    private void ShowTiming(OrderTiming? timing)
    {
        if (timing == Timing) return;
        Timing = timing;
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
    private (object? Target, IReadOnlyList<HudMenuItem> Items) Find(object inHand, Vector2 at)
    {
        var spot = _spotAt(at);
        foreach (var target in _targetsAt(at))
            if (_orders.At(inHand, target, spot) is { Count: > 0 } items) return (target, items);
        return (null, []);
    }

    private string NameOf(object subject) => subject switch
    {
        Vehicle vehicle => vehicle.Name,
        FarmImplement implement => implement.Implement.Name,
        FarmyardArea farmyard => farmyard.Farmyard.Name,
        FieldPixels field => field.Field.Name,
        GrabbedField grabbed => grabbed.Field.Pixels.Field.Name,
        GrabbedFieldJobs grabbed => $"Copy jobs of {grabbed.Field}",
        GrabbedJob grabbed => HudText.Name(grabbed.Role, grabbed.Job, _simulation),
        PlannedStep planned => HudText.Name(planned.Step, _simulation),
        PlanSpot { WaitUntilMs: { } untilMs } spot => $"{spot.Vehicle.Name}, not before {HudText.When(_simulation.DateAt(untilMs), _simulation.DateAt(_simulation.NowMs))}",
        PlanSpot { Before: { } step } spot => $"{spot.Vehicle.Name}, before {HudText.Name(step, _simulation)}",
        PlanSpot spot => $"{spot.Vehicle.Name}, at the end",
        _ => throw new ArgumentException($"{subject} has no name.", nameof(subject)),
    };
}
