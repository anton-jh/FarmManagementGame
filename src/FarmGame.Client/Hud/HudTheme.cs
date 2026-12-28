using Godot;

namespace FarmGame.Client.Hud;

/// <summary>The one look all interface controls share.</summary>
public static class HudTheme
{
    public const int Gap = 8;

    /// <summary>How far the mouse moves with a button down before that is a drag, not a shaky click.</summary>
    public const float DragStartPx = 4;

    /// <summary>Label styles, set as a control's theme type variation.</summary>
    public static readonly StringName Title = "Title", Muted = "Muted", Heading = "Heading";

    /// <summary>Panel styles, set as a control's theme type variation.</summary>
    public static readonly StringName BottomBar = "BottomBar", Tag = "Tag", HoverTag = "HoverTag", FrontTag = "FrontTag", Readout = "Readout";

    /// <summary>A button with a picture and text of its own, set as its theme type variation.</summary>
    public static readonly StringName Card = "Card";

    public static readonly Color Text = new("e6e9e4");
    public static readonly Color MutedText = new("9aa19d");
    public static readonly Color DarkText = new("1b1e1f");
    public static readonly Color Surface = new("17191bf4");
    public static readonly Color Light = new("e2e5de");
    public static readonly Color Line = new("33393a");
    public static readonly Color StrongLine = new("566062");
    public static readonly Color JobDone = new("fbd17a");
    public static readonly Color JobLeft = new("ad8646");
    public static readonly Color JobPlanned = new("445250");
    public static readonly Color Implements = new("36505f");
    public static readonly Color Drive = new("7d8a88");
    public static readonly Color Alert = new("f0876a");

    private static readonly Color Raised = new("272c2e");
    private static readonly Color Hover = new("3a4244");

    /// <summary>The controls that look like buttons.</summary>
    private static readonly string[] ButtonTypes = ["Button", "MenuButton"];

    public static Theme Create()
    {
        var regular = LoadFont("IBMPlexSansCondensed-Regular.ttf");
        var bold = LoadFont("IBMPlexSansCondensed-SemiBold.ttf");
        var theme = new Theme { DefaultFont = regular, DefaultFontSize = 16 };

        theme.SetColor("font_color", "Label", Text);
        AddLabel(theme, Title, bold, 19, Text);
        AddLabel(theme, Heading, bold, 16, Text);
        AddLabel(theme, Muted, regular, 15, MutedText);

        theme.SetStylebox("panel", "PanelContainer", Box(Surface, 12, border: true));
        AddPanel(theme, BottomBar, Box(new Color(Surface, 1), 0, border: false));
        AddPanel(theme, Tag, Box(new Color(Surface, 0.9f), 6, border: false));
        var hoverTag = Box(Hover, 6, border: true);
        hoverTag.BorderColor = Light;
        AddPanel(theme, HoverTag, hoverTag);
        AddPanel(theme, FrontTag, Box(Light, 6, border: false));
        AddPanel(theme, Readout, Box(new Color(Surface, 0.7f), 8, border: false));

        theme.SetConstant("separation", "HBoxContainer", Gap);
        theme.SetConstant("separation", "VBoxContainer", Gap);
        theme.SetConstant("scrollbar_h_separation", "ScrollContainer", Gap);
        theme.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = Line, Thickness = 1 });

        foreach (var (state, box, text) in new[]
                 {
                     ("normal", Raised, Text), ("hover", Hover, Text), ("pressed", Light, DarkText), ("hover_pressed", Light, DarkText),
                 })
        {
            var button = Box(box, 5, border: false);
            button.ContentMarginLeft = button.ContentMarginRight = 11;
            foreach (var type in ButtonTypes)
            {
                theme.SetStylebox(state, type, button);
                theme.SetColor(state == "normal" ? "font_color" : $"font_{state}_color", type, text);
            }
        }
        foreach (var type in ButtonTypes)
        {
            theme.SetStylebox("disabled", type, theme.GetStylebox("normal", type));
            theme.SetColor("font_disabled_color", type, StrongLine);
            theme.SetStylebox("focus", type, new StyleBoxEmpty());
        }

        var card = Box(Hover, HudTheme.Gap, border: true);
        card.BorderColor = Light;
        theme.SetTypeVariation(Card, "Button");
        theme.SetStylebox("normal", Card, Box(Raised, HudTheme.Gap, border: true));
        foreach (var state in new[] { "hover", "pressed", "hover_pressed" }) theme.SetStylebox(state, Card, card);

        theme.SetStylebox("panel", "PopupMenu", Box(Surface, 8, border: true));
        theme.SetStylebox("hover", "PopupMenu", Box(Hover, 0, border: false));
        theme.SetColor("font_color", "PopupMenu", Text);
        theme.SetColor("font_hover_color", "PopupMenu", Text);

        theme.SetStylebox("panel", "AcceptDialog", Box(Surface, 2 * Gap, border: true));

        theme.SetStylebox("panel", "TooltipPanel", Box(Surface, 8, border: true));
        theme.SetColor("font_color", "TooltipLabel", Text);
        return theme;
    }

    private static void AddLabel(Theme theme, StringName name, Font font, int size, Color colour)
    {
        theme.SetTypeVariation(name, "Label");
        theme.SetFont("font", name, font);
        theme.SetFontSize("font_size", name, size);
        theme.SetColor("font_color", name, colour);
    }

    private static void AddPanel(Theme theme, StringName name, StyleBox box)
    {
        theme.SetTypeVariation(name, "PanelContainer");
        theme.SetStylebox("panel", name, box);
    }

    private static StyleBoxFlat Box(Color colour, int margin, bool border)
    {
        var box = new StyleBoxFlat { BgColor = colour };
        box.SetContentMarginAll(margin);
        if (border)
        {
            box.SetBorderWidthAll(1);
            box.BorderColor = Line;
        }
        return box;
    }

    /// <summary>Read straight from the file, so the font needs no import step in the Godot editor.</summary>
    private static FontFile LoadFont(string file)
    {
        var path = $"res://Hud/Fonts/{file}";
        var data = Godot.FileAccess.GetFileAsBytes(path);
        if (data.Length == 0) throw new InvalidDataException($"The font '{path}' can't be read: {Godot.FileAccess.GetOpenError()}.");
        return new FontFile { Data = data };
    }
}
