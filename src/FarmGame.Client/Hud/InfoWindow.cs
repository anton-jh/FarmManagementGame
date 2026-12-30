using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// A window about one thing on the farm: a title, buttons to pin and close it, and rows of information, which scroll if
/// there is no room for all. It stays at its distance from the right edge until it is dragged by its title, which pins it.
/// </summary>
public abstract partial class InfoWindow : PanelContainer
{
    private readonly VBoxContainer _content = new() { SizeFlagsHorizontal = SizeFlags.ExpandFill };

    /// <summary>Always keeps room for its bar. Otherwise the bar's coming and going would change how the contents wrap, and so their height, which can go on forever.</summary>
    private readonly ScrollContainer _scroll = new() { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Reserve };

    private readonly Button _pin = new() { Text = "Pin", TooltipText = "Keep open when another window opens", ToggleMode = true, FocusMode = FocusModeEnum.None };
    private readonly string _title;

    /// <summary>Where the window was when its title was pressed, and how far the mouse has moved since.</summary>
    private (Vector2 From, Vector2 By)? _drag;

    private bool _isDocked = true;

    protected InfoWindow(string title, float widthPx = 320)
    {
        _title = title;
        CustomMinimumSize = new Vector2(widthPx, 0);
        GrowHorizontal = GrowDirection.Begin;
        // The mouse wheel doesn't zoom the map behind it.
        MouseForcePassScrollEvents = false;
    }

    public event Action? Closed;

    /// <summary>Raised when the window is pressed anywhere, so it can come to the front.</summary>
    public event Action? Pressed;

    /// <summary>Whether it stays open when another window opens.</summary>
    public bool IsPinned
    {
        get => _pin.ButtonPressed;
        set => _pin.ButtonPressed = value;
    }

    /// <summary>What doesn't fit in it scrolls.</summary>
    public float MostHeightPx
    {
        get;
        set
        {
            field = value;
            if (IsNodeReady()) Fit();
        }
    }

    /// <summary>The <see cref="Vehicle"/> or <see cref="FarmImplement"/> shown at a screen position, apart from the one the window is about.</summary>
    public virtual object? MachineAt(Vector2 screen) => null;

    /// <summary>Brings the contents up to date.</summary>
    protected abstract void ShowNow();

    public override void _Ready()
    {
        var header = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        header.AddChild(new Label { Text = _title, ThemeTypeVariation = HudTheme.Title, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        header.AddChild(_pin);
        var close = new Button { Text = "×", FocusMode = FocusModeEnum.None };
        close.Pressed += () => Closed?.Invoke();
        header.AddChild(close);
        var frame = new VBoxContainer();
        frame.AddChild(header);
        frame.AddChild(new HSeparator());
        frame.AddChild(_scroll);
        _scroll.AddChild(_content);
        AddChild(frame);
        header.GuiInput += Drag;
        Build();
        // Buttons that wrap change the height only once they are laid out.
        _content.MinimumSizeChanged += Fit;
        Refresh();
    }

    /// <summary>Makes the contents once, with <see cref="AddSection"/> and <see cref="AddContent"/>.</summary>
    protected abstract void Build();

    public void Refresh()
    {
        ShowNow();
        Fit();
    }

    /// <summary>Makes it as high as its contents need or as there is room for, and keeps it inside the area for windows.</summary>
    public void Fit()
    {
        var frameHeight = GetCombinedMinimumSize().Y - _scroll.CustomMinimumSize.Y;
        var room = Math.Max(0, MostHeightPx - frameHeight);
        _scroll.CustomMinimumSize = new Vector2(0, Math.Min(_content.GetCombinedMinimumSize().Y, room));
        var right = Position.X + Size.X;
        ResetSize();
        Position = Inside(_isDocked ? new Vector2(right - Size.X, Position.Y) : Position);
    }

    /// <summary>Call when the area for windows has become wider or narrower.</summary>
    public void FollowEdge(float byPx)
    {
        if (_isDocked) Position += new Vector2(byPx, 0);
    }

    protected InfoRows AddSection(string? heading = null)
    {
        if (heading is not null) AddHeading(heading);
        var rows = new InfoRows();
        AddContent(rows);
        return rows;
    }

    protected Label AddHeading(string text)
    {
        var heading = new Label { Text = text, ThemeTypeVariation = HudTheme.Heading };
        AddContent(heading);
        return heading;
    }

    protected void AddContent(Control control) => _content.AddChild(control);

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left } press) return;
        if (!press.Pressed) _drag = null;
        else if (GetViewport().GuiGetHoveredControl() is { } under && (under == this || IsAncestorOf(under))) Pressed?.Invoke();
    }

    private void Drag(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) _drag = (Position, Vector2.Zero);
        else if (@event is InputEventMouseMotion motion && _drag is var (from, by))
        {
            by += motion.Relative;
            _drag = (from, by);
            if (Position == from && by.Length() < HudTheme.DragStartPx) return;
            IsPinned = true;
            (_isDocked, GrowHorizontal) = (false, GrowDirection.End);
            Position = Inside(from + by);
        }
    }

    private Vector2 Inside(Vector2 position) => position.Round().Clamp(Vector2.Zero, (GetParentAreaSize() - Size).Max(Vector2.Zero));
}
