using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>A window about one thing on the farm: a title, a close button and rows of information. Dragged by its title.</summary>
public abstract partial class InfoWindow : PanelContainer
{
    private const float WidthPx = 320;

    private readonly VBoxContainer _content = new();
    private readonly string _title;
    private bool _dragging;

    protected InfoWindow(string title)
    {
        _title = title;
        CustomMinimumSize = new Vector2(WidthPx, 0);
    }

    public event Action? Closed;

    /// <summary>Raised when the window is pressed anywhere, so it can come to the front.</summary>
    public event Action? Pressed;

    /// <summary>The fields to mark on the map while this window is in front.</summary>
    public abstract IReadOnlyList<FieldPixels> ShownFields { get; }

    /// <summary>The vehicle whose path to show on the map while this window is in front.</summary>
    public abstract Vehicle? ShownVehicle { get; }

    /// <summary>Brings the contents up to date.</summary>
    protected abstract void ShowNow();

    public override void _Ready()
    {
        var header = new HBoxContainer { MouseFilter = MouseFilterEnum.Pass };
        header.AddChild(new Label { Text = _title, ThemeTypeVariation = HudTheme.Title, SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var close = new Button { Text = "×", FocusMode = FocusModeEnum.None };
        close.Pressed += () => Closed?.Invoke();
        header.AddChild(close);
        AddChild(_content);
        _content.AddChild(header);
        _content.AddChild(new HSeparator());
        header.GuiInput += Drag;
        Build();
        Refresh();
    }

    /// <summary>Makes the contents once, with <see cref="AddSection"/> and <see cref="AddContent"/>.</summary>
    protected abstract void Build();

    public void Refresh()
    {
        ShowNow();
        // A window only grows by itself when rows are added; this lets it shrink again.
        ResetSize();
    }

    protected InfoRows AddSection(string? heading = null)
    {
        if (heading is not null) AddHeading(heading);
        var rows = new InfoRows();
        AddContent(rows);
        return rows;
    }

    protected void AddHeading(string text) => AddContent(new Label { Text = text, ThemeTypeVariation = HudTheme.Heading });

    protected void AddContent(Control control) => _content.AddChild(control);

    public override void _Input(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { ButtonIndex: MouseButton.Left } press) return;
        if (!press.Pressed) _dragging = false;
        else if (GetViewport().GuiGetHoveredControl() is { } under && (under == this || IsAncestorOf(under))) Pressed?.Invoke();
    }

    private void Drag(InputEvent @event)
    {
        if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) _dragging = true;
        else if (@event is InputEventMouseMotion motion && _dragging)
            Position = (Position + motion.Relative).Clamp(Vector2.Zero, (GetParentAreaSize() - Size).Max(Vector2.Zero));
    }
}
