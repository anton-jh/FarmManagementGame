using FarmGame.Client.Hud;
using Godot;

namespace FarmGame.Client.Menus;

/// <summary>A panel in the middle of the screen with a title and things below each other.</summary>
public sealed partial class MenuPanel : CenterContainer
{
    private const int ButtonWidthPx = 280;

    private readonly VBoxContainer _rows = new();

    public MenuPanel(string title, params ReadOnlySpan<Control> rows)
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        var panel = new PanelContainer { ThemeTypeVariation = HudTheme.Menu };
        panel.AddChild(_rows);
        AddChild(panel);
        _rows.AddChild(new Label { Text = title, ThemeTypeVariation = HudTheme.MenuTitle });
        foreach (var row in rows) _rows.AddChild(row);
    }

    public static Button Button(string text, Action pressed)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(ButtonWidthPx, 0) };
        button.Pressed += pressed;
        return button;
    }
}
