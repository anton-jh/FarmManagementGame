using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// A menu of orders around the pointer. Options about the jobs of a field are in a grid to the right, and all others
/// are around the middle, each always in the same direction. Close to the middle, the direction of the pointer is
/// enough to choose one. The middle shows when orders take effect. When Ctrl or Shift is pressed or let go, the menu
/// shows what can be done then. A click in the middle or outside closes it, and so does Esc.
/// </summary>
public sealed partial class OrderMenu : Popup
{
    /// <summary>How far from the middle the direction starts and stops to count.</summary>
    private const float LeastDirectionPx = 20, MostDirectionPx = 120;

    /// <summary>How far an option's direction may be from the pointer's, as a cosine.</summary>
    private static readonly float LeastAlignment = MathF.Cos(MathF.PI / 4);

    private const float RowPx = 44;

    /// <summary>From the middle to the options level with it, to those above and below, and to the grid.</summary>
    private const float SidePx = 34, OtherSidePx = 28, GridPx = 40;

    private readonly Vector2 _at;
    private readonly Func<OrderChoices> _find;
    private readonly Action<OrderOption> _chosen;

    /// <summary>Covers the whole screen, so that every click comes here.</summary>
    private readonly Control _all = new() { MouseFilter = Control.MouseFilterEnum.Ignore };

    /// <summary>All options.</summary>
    private readonly List<OptionBox> _boxes = [];

    /// <summary>The options around the middle, and their directions from it, with a length of 1.</summary>
    private readonly List<(OptionBox Box, Vector2 Direction)> _ring = [];

    /// <summary>Everything in the menu, and its place seen from the middle.</summary>
    private readonly List<(Control Part, Rect2 Place)> _parts = [];

    private OrderChoices _choices = OrderChoices.None;
    private JobGridView? _grid;
    private MenuCaption _caption = null!;
    private OrderTiming _keys;
    private Vector2 _middle;
    private Vector2 _pointer;
    private bool _hasPointerMoved;
    private OptionBox? _pointed;

    /// <summary>What the left button was pressed on. Null while it isn't held, and its box is null for nothing.</summary>
    private (OptionBox? On, bool IsHeld) _pressed;

    private OrderMenu(Vector2 at, Func<OrderChoices> find, Action<OrderOption> chosen)
    {
        (_at, _find, _chosen, _pointer) = (at, find, chosen, at);
        (Transparent, TransparentBg) = (true, true);
        _all.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_all);
        PopupHide += QueueFree;
    }

    /// <summary>Opens a menu, unless there is nothing to do. It is gone once it closes.</summary>
    /// <param name="at">Where on the screen.</param>
    /// <param name="find">Finds what can be done with the keys held then.</param>
    /// <param name="chosen">Called with the option chosen, once the menu has closed.</param>
    public static void Open(Node owner, Vector2 at, Func<OrderChoices> find, Action<OrderOption> chosen)
    {
        if (find().Possible.Count == 0) return;
        var menu = new OrderMenu(at, find, chosen);
        owner.AddChild(menu);
        // Popup() would shrink it to what fits on the main monitor, which may not be the one the game is on.
        menu.Size = (Vector2I)owner.GetViewport().GetVisibleRect().Size;
        menu.Show();
        menu.Fill();
    }

    public override void _Process(double delta)
    {
        if (OrderMark.ByKeys != _keys) Fill();
        // What is where is known only once the menu has been laid out.
        Point(OptionAt(_pointer));
    }

    public override void _Input(InputEvent @event)
    {
        switch (@event)
        {
            case InputEventMouseMotion motion:
                _pointer = motion.Position;
                _hasPointerMoved |= _pointer.DistanceTo(_at) >= HudTheme.DragStartPx;
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } left:
                _pointer = left.Position;
                var option = OptionAt(_pointer);
                if (left.Pressed) _pressed = (option, true);
                else if (_pressed.IsHeld)
                {
                    var pressedOn = _pressed.On;
                    _pressed = default;
                    if (option == pressedOn) Click(option);
                }
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Right or MouseButton.Middle, Pressed: true }:
                Hide();
                break;
            default:
                return;
        }
        SetInputAsHandled();
    }

    private void Click(OptionBox? box)
    {
        if (box is null)
        {
            if (!IsOnPart(_pointer)) Hide();
            return;
        }
        if (box.Option.Problem is not null) return;
        Hide();
        _chosen(box.Option);
    }

    /// <summary>Whether a position is on something other than the middle.</summary>
    private bool IsOnPart(Vector2 at)
    {
        if (at.DistanceTo(_middle) < LeastDirectionPx) return false;
        foreach (var (part, _) in _parts)
            if (part.GetGlobalRect().HasPoint(at)) return true;
        return false;
    }

    private OptionBox? OptionAt(Vector2 at)
    {
        foreach (var box in _boxes)
            if (box.GetGlobalRect().HasPoint(at)) return box;
        var from = at - _middle;
        if (!_hasPointerMoved || IsOnPart(at) || from.Length() is < LeastDirectionPx or > MostDirectionPx) return null;
        var (nearest, best) = ((OptionBox?)null, LeastAlignment);
        foreach (var (box, direction) in _ring)
            if (direction.Dot(from.Normalized()) is var alignment && alignment >= best) (nearest, best) = (box, alignment);
        return nearest;
    }

    private void Point(OptionBox? box)
    {
        if (box == _pointed) return;
        if (_pointed is not null) _pointed.IsPointed = false;
        _pointed = box;
        if (box is not null) box.IsPointed = true;
        if (_grid is not null) _grid.Preview = box?.Option is { Problem: null, Preview: { } preview } ? preview : null;
        if (box is null) _caption.Show(_choices);
        else _caption.Show(box.Option);
    }

    /// <summary>Shows what can be done with the keys held now.</summary>
    private void Fill()
    {
        foreach (var (part, _) in _parts) part.QueueFree();
        _parts.Clear();
        _ring.Clear();
        _boxes.Clear();
        (_keys, _choices, _pointed, _pressed) = (OrderMark.ByKeys, _find(), null, default);
        var timing = _choices.Timing ?? _keys;
        _caption = new MenuCaption();
        _caption.Show(_choices);

        var middle = new PanelContainer { ThemeTypeVariation = HudTheme.TagOf(timing), MouseFilter = Control.MouseFilterEnum.Ignore };
        middle.AddChild(new TextureRect { Texture = OrderMark.Icon(timing, _all), MouseFilter = Control.MouseFilterEnum.Ignore });
        Add(middle, size => -size / 2);

        foreach (var option in _choices.Ring)
        {
            var box = OptionBox.Named(option, _all);
            var (side, row) = option.Place;
            var y = row * RowPx;
            var x = row == 0 ? SidePx : OtherSidePx;
            // Beside a grid, there is room only to the left of it.
            Add(box, size => new Vector2(side switch
            {
                RingSide.Right => x,
                RingSide.Middle when _choices.Jobs is null => -size.X / 2,
                RingSide.Middle => OtherSidePx - size.X,
                _ => -x - size.X,
            }, y - size.Y / 2));
            _ring.Add((box, new Vector2(side switch { RingSide.Left => -x, RingSide.Right => x, _ => 0 }, y).Normalized()));
            _boxes.Add(box);
        }

        _grid = null;
        if (_choices.Jobs is { } jobs)
        {
            var leftPx = -_parts.Min(p => p.Place.Position.X);
            var grid = _grid = new JobGridView(jobs, timing, Size.X - leftPx - GridPx - 2 * HudTheme.Gap, _caption);
            Add(grid, _ => new Vector2(GridPx, -grid.FirstRowPx));
            _boxes.AddRange(grid.Boxes);
        }
        else
        {
            var panel = new PanelContainer { ThemeTypeVariation = HudTheme.TagOf(timing), MouseFilter = Control.MouseFilterEnum.Ignore };
            panel.AddChild(_caption);
            var below = _parts.Max(p => p.Place.End.Y) + HudTheme.Gap;
            Add(panel, size => new Vector2(-size.X / 2, below));
        }
        Place();
    }

    /// <param name="place">Finds the top left corner, seen from the middle, for its size.</param>
    private void Add(Control part, Func<Vector2, Vector2> place)
    {
        _all.AddChild(part);
        var size = part.GetCombinedMinimumSize();
        _parts.Add((part, new Rect2(place(size), size)));
    }

    /// <summary>Puts the middle where the pointer was, or as close to it as everything fits on the screen.</summary>
    private void Place()
    {
        var bounds = _parts.Select(p => p.Place).Aggregate((a, b) => a.Merge(b)).Grow(HudTheme.Gap);
        var first = -bounds.Position;
        _middle = _at.Clamp(first, first.Max(Size - bounds.End)).Round();
        foreach (var (part, place) in _parts) (part.Position, part.Size) = (_middle + place.Position.Round(), place.Size);
    }
}
