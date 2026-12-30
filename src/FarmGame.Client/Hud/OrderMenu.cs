using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// A menu of orders around the pointer. Options about the jobs a field has are in a grid to the right, and all others
/// are around the middle, each always in the same direction. Close to the middle, the direction of the pointer is
/// enough to choose one. The middle shows when orders take effect. When Ctrl or Shift is pressed or let go, the menu
/// shows what can be done then. Below, a note says what a button doesn't say itself while the pointer is on it. A click
/// in the middle or outside closes the menu, and so does Esc.
/// </summary>
public sealed partial class OrderMenu : Popup
{
    /// <summary>How far from the middle the direction starts and stops to count.</summary>
    private const float LeastDirectionPx = 20, MostDirectionPx = 120;

    /// <summary>How far an option's direction may be from the pointer's, as a cosine.</summary>
    private static readonly float LeastAlignment = MathF.Cos(MathF.PI / 4);

    private const float RowPx = 44;

    /// <summary>From the middle to the options level with it and to the grid, and to the options above and below.</summary>
    private const float SidePx = 34, OtherSidePx = 28;

    private readonly Vector2 _at;
    private readonly Func<OrderChoices> _find;
    private readonly Action<OrderOption> _chosen;

    /// <summary>Covers the whole screen, so that every click comes here.</summary>
    private readonly Control _all = new() { MouseFilter = Control.MouseFilterEnum.Ignore };

    private readonly PanelContainer _note = new() { ThemeTypeVariation = HudTheme.Tag, MouseFilter = Control.MouseFilterEnum.Ignore };
    private readonly Label _noteText = new();

    /// <summary>All options.</summary>
    private readonly List<OptionBox> _boxes = [];

    /// <summary>The options around the middle, and their directions from it, with a length of 1.</summary>
    private readonly List<(OptionBox Box, Vector2 Direction)> _ring = [];

    /// <summary>Everything in the menu, and its place seen from the middle.</summary>
    private readonly List<(Control Part, Rect2 Place)> _parts = [];

    private OrderChoices _choices = OrderChoices.None;
    private JobGridView? _grid;

    /// <summary>Finds the top left corner of the note, seen from the middle, for its size.</summary>
    private Func<Vector2, Vector2> _notePlace = _ => Vector2.Zero;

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
        _note.AddChild(_noteText);
        AddChild(_note);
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
        ShowNote();
    }

    private void ShowNote()
    {
        var text = _pointed?.Note ?? (_choices.Possible.Count == 0 ? "Nothing to do then" : null);
        _note.Visible = text is not null;
        if (text is null) return;
        _noteText.Text = text;
        _noteText.ThemeTypeVariation = _pointed?.Option.Problem is null ? "" : HudTheme.Problem;
        _note.ResetSize();
        var margin = new Vector2(HudTheme.Gap, HudTheme.Gap);
        _note.Position = (_middle + _notePlace(_note.Size)).Clamp(margin, margin.Max(Size - _note.Size - margin)).Round();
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

        var middle = new PanelContainer { ThemeTypeVariation = HudTheme.TagOf(timing), MouseFilter = Control.MouseFilterEnum.Ignore };
        middle.AddChild(new TextureRect { Texture = OrderMark.Icon(timing, _all), MouseFilter = Control.MouseFilterEnum.Ignore });
        var bounds = Add(middle, size => -size / 2);

        foreach (var option in _choices.Ring)
        {
            var box = OptionBox.Named(option, _all);
            var (side, row) = option.Place;
            var y = row * RowPx;
            var x = row == 0 ? SidePx : OtherSidePx;
            // Beside a grid, there is room only to the left of it.
            bounds = bounds.Merge(Add(box, size => new Vector2(side switch
            {
                RingSide.Right => x,
                RingSide.Middle when _choices.Jobs is null => -size.X / 2,
                RingSide.Middle => OtherSidePx - size.X,
                _ => -x - size.X,
            }, y - size.Y / 2)));
            _ring.Add((box, new Vector2(side switch { RingSide.Left => -x, RingSide.Right => x, _ => 0 }, y).Normalized()));
            _boxes.Add(box);
        }

        _grid = null;
        if (_choices.Jobs is { } jobs)
        {
            var grid = _grid = new JobGridView(jobs, OrderMark.Colour(timing));
            var place = Add(grid, _ => new Vector2(SidePx, -grid.FirstRowPx));
            _boxes.AddRange(grid.Boxes);
            bounds = bounds.Merge(place.GrowSide(Side.Right, grid.AddedRoomPx));
            _notePlace = _ => new Vector2(SidePx, place.End.Y + HudTheme.Gap / 2);
        }
        else
        {
            var below = bounds.End.Y + HudTheme.Gap;
            _notePlace = size => new Vector2(-size.X / 2, below);
        }
        var noteHeight = new Vector2(0, _note.GetCombinedMinimumSize().Y);
        Place(bounds.Merge(new Rect2(_notePlace(noteHeight), noteHeight)).Grow(HudTheme.Gap));
        ShowNote();
    }

    /// <param name="place">Finds the top left corner, seen from the middle, for its size.</param>
    /// <returns>Its place, seen from the middle.</returns>
    private Rect2 Add(Control part, Func<Vector2, Vector2> place)
    {
        _all.AddChild(part);
        var size = part.GetCombinedMinimumSize();
        var placed = new Rect2(place(size), size);
        _parts.Add((part, placed));
        return placed;
    }

    /// <summary>Puts the middle where the pointer was, or as close to it as everything fits on the screen.</summary>
    /// <param name="bounds">Of everything, seen from the middle.</param>
    private void Place(Rect2 bounds)
    {
        var first = -bounds.Position;
        _middle = _at.Clamp(first, first.Max(Size - bounds.End)).Round();
        foreach (var (part, place) in _parts) (part.Position, part.Size) = (_middle + place.Position.Round(), place.Size);
    }
}
