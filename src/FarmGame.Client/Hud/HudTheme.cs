using Godot;

namespace FarmGame.Client.Hud;

/// <summary>The one look all interface controls share.</summary>
public static class HudTheme
{
    public const int Gap = 8;
    private static readonly Color Panel = new("22292eea");
    private static readonly Color Raised = new("3a454c");
    private static readonly Color Hover = new("4b5962");
    private static readonly Color Accent = new("d8902f");
    private static readonly Color Text = new("eef2f3");

    public static Theme Create()
    {
        var theme = new Theme { DefaultFontSize = 15 };
        theme.SetStylebox("panel", "PanelContainer", Box(Panel, 12));
        theme.SetColor("font_color", "Label", Text);
        theme.SetConstant("separation", "HBoxContainer", Gap);
        theme.SetConstant("separation", "VBoxContainer", Gap);
        foreach (var (state, colour) in new[] { ("normal", Raised), ("hover", Hover), ("pressed", Accent), ("hover_pressed", Accent) })
            theme.SetStylebox(state, "Button", Box(colour, 7));
        theme.SetStylebox("focus", "Button", new StyleBoxEmpty());
        foreach (var state in new[] { "font_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
            theme.SetColor(state, "Button", Text);
        return theme;
    }

    private static StyleBoxFlat Box(Color colour, int margin)
    {
        var box = new StyleBoxFlat { BgColor = colour };
        box.SetCornerRadiusAll(6);
        box.SetContentMarginAll(margin);
        return box;
    }
}
