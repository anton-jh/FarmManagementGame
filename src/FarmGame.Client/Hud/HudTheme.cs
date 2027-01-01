using System.Globalization;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>The one look all interface controls share.</summary>
public static class HudTheme
{
    public const int Gap = 8;

    /// <summary>How far the mouse moves with a button down before that is a drag, not a shaky click.</summary>
    public const float DragStartPx = 4;

    /// <summary>Label styles, set as a control's theme type variation.</summary>
    public static readonly StringName Title = "Title", Muted = "Muted", Heading = "Heading", Problem = "Problem", MenuTitle = "MenuTitle";

    /// <summary>The style of text right on the map, with an edge instead of a box behind it.</summary>
    public static readonly StringName OnMap = "OnMap";

    /// <summary>Panel styles, set as a control's theme type variation.</summary>
    public static readonly StringName BottomBar = "BottomBar", PlanningBar = "PlanningBar", Tag = "Tag", HoverTag = "HoverTag", FrontTag = "FrontTag", Readout = "Readout", Menu = "Menu";

    /// <summary>Panel styles for something the player can choose, without and with the pointer on it. The small ones are for many close together.</summary>
    public static readonly StringName Option = "Option", PointedOption = "PointedOption", SmallOption = "SmallOption", PointedSmallOption = "PointedSmallOption";

    /// <summary>The theme type that has the icons of order timings.</summary>
    public static readonly StringName OrderIcons = "Order";

    /// <summary>A button with a picture and text of its own, set as its theme type variation.</summary>
    public static readonly StringName Card = "Card";

    /// <summary>A button that is blue while it is on, set as its theme type variation.</summary>
    public static readonly StringName PlanToggle = "PlanToggle";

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
    public static readonly Color Implements = new("353b40");
    public static readonly Color Drive = new("7d8a88");
    public static readonly Color Alert = new("f0876a");

    /// <summary>Over what a menu keeps the player from.</summary>
    public static readonly Color Shade = new("0000008c");

    /// <summary>Only for orders done at once, and only for those done later.</summary>
    public static readonly Color AtOnce = new("ffc247"), Later = new("6fb4f0");

    /// <summary>The edge that keeps things drawn right on the map legible on any ground.</summary>
    public const int OnMapEdgePx = 3;

    private const int OrderEdgePx = 2;
    private const int OrderIconPx = 16;

    private static readonly Color Raised = new("272c2e");
    private static readonly Color Hover = new("3a4244");

    /// <summary>Behind the row of a list that the pointer is over.</summary>
    public static Color HoveredRow => Raised;

    /// <summary>The controls that look like buttons.</summary>
    private static readonly string[] ButtonTypes = ["Button", "MenuButton"];

    /// <summary>A play sign, in front of a bar for first and behind it for last, and a clock for planned. In a square of 16 by 16, with {0} for the colour.</summary>
    private static readonly (OrderTiming Timing, StringName Name, StringName Tag, StringName Menu, string Shape)[] Orders =
    [
        (OrderTiming.Replace, "Replace", "ReplaceTag", "ReplaceMenu", "<path d='M4 2 L14 8 L4 14 Z' fill='{0}'/>"),
        (OrderTiming.First, "First", "FirstTag", "FirstMenu", "<path d='M1 2 L10 8 L1 14 Z M12 2 H15 V14 H12 Z' fill='{0}'/>"),
        (OrderTiming.Last, "Last", "LastTag", "LastMenu", "<path d='M1 2 H4 V14 H1 Z M6 2 L15 8 L6 14 Z' fill='{0}'/>"),
        (OrderTiming.Planned, "Planned", "PlannedTag", "PlannedMenu", "<circle cx='8' cy='8' r='6.2' fill='none' stroke='{0}' stroke-width='1.8'/><path d='M8 4.2 V8.4 H11' fill='none' stroke='{0}' stroke-width='1.8'/>"),
    ];

    public static StringName IconName(OrderTiming timing) => Orders[(int)timing].Name;

    /// <summary>The style of a panel about an order.</summary>
    public static StringName TagOf(OrderTiming timing) => Orders[(int)timing].Tag;

    /// <summary>The style of a list of orders.</summary>
    public static StringName MenuOf(OrderTiming timing) => Orders[(int)timing].Menu;

    public static Theme Create()
    {
        var regular = LoadFont("IBMPlexSansCondensed-Regular.ttf");
        var bold = LoadFont("IBMPlexSansCondensed-SemiBold.ttf");
        var theme = new Theme { DefaultFont = regular, DefaultFontSize = 16 };

        theme.SetColor("font_color", "Label", Text);
        AddLabel(theme, Title, bold, 19, Text);
        AddLabel(theme, Heading, bold, 16, Text);
        AddLabel(theme, Muted, regular, 15, MutedText);
        AddLabel(theme, Problem, regular, 16, Alert);
        AddLabel(theme, MenuTitle, bold, 28, Text);
        AddLabel(theme, OnMap, bold, 19, Text);

        theme.SetStylebox("panel", "PanelContainer", Box(Surface, 12, border: true));
        AddPanel(theme, BottomBar, Box(new Color(Surface, 1), 0, border: false));
        var planningBar = Box(new Color(Surface, 1), 0, border: false);
        (planningBar.BorderWidthTop, planningBar.BorderColor) = (3, Later);
        AddPanel(theme, PlanningBar, planningBar);
        AddPanel(theme, Tag, Box(new Color(Surface, 0.9f), 6, border: false));
        var hoverTag = Box(Hover, 6, border: true);
        hoverTag.BorderColor = Light;
        AddPanel(theme, HoverTag, hoverTag);
        AddPanel(theme, FrontTag, Box(Light, 6, border: false));
        foreach (var (option, pointed, margin) in new[] { (Option, PointedOption, 6), (SmallOption, PointedSmallOption, 3) })
        {
            AddPanel(theme, option, Box(Raised, margin, border: true));
            var pointedBox = Box(Hover, margin, border: true);
            pointedBox.BorderColor = Light;
            AddPanel(theme, pointed, pointedBox);
        }
        AddPanel(theme, Menu, Box(Surface, 3 * Gap, border: true));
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

        var line = Box(Raised, Gap, border: true);
        theme.SetStylebox("normal", "LineEdit", line);
        theme.SetStylebox("focus", "LineEdit", new StyleBoxEmpty());
        theme.SetColor("font_color", "LineEdit", Text);

        theme.SetStylebox("background", "ProgressBar", Box(Raised, 0, border: true));
        theme.SetStylebox("fill", "ProgressBar", Box(JobDone, 0, border: false));

        theme.SetTypeVariation(PlanToggle, "Button");
        var planToggled = Box(Later, 5, border: false);
        planToggled.ContentMarginLeft = planToggled.ContentMarginRight = 11;
        foreach (var state in new[] { "pressed", "hover_pressed" }) theme.SetStylebox(state, PlanToggle, planToggled);

        var card = Box(Hover, HudTheme.Gap, border: true);
        card.BorderColor = Light;
        theme.SetTypeVariation(Card, "Button");
        theme.SetStylebox("normal", Card, Box(Raised, HudTheme.Gap, border: true));
        foreach (var state in new[] { "hover", "pressed", "hover_pressed" }) theme.SetStylebox(state, Card, card);

        theme.SetStylebox("panel", "PopupMenu", Box(Surface, 8, border: true));
        theme.SetStylebox("hover", "PopupMenu", Box(Hover, 0, border: false));
        theme.SetColor("font_color", "PopupMenu", Text);
        theme.SetColor("font_hover_color", "PopupMenu", Text);

        foreach (var (timing, name, tag, menu, shape) in Orders)
        {
            theme.SetIcon(name, OrderIcons, MenuIcons.Draw(string.Format(CultureInfo.InvariantCulture, shape, $"#{OrderMark.Colour(timing).ToHtml(false)}"), OrderIconPx));
            AddPanel(theme, tag, OrderBox(timing, 6));
            theme.SetTypeVariation(menu, "PopupMenu");
            theme.SetStylebox("panel", menu, OrderBox(timing, 8));
        }
        MenuIcons.AddTo(theme);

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

    /// <summary>The edge shows when an order takes effect: dashed for planned ones and solid for all others.</summary>
    private static StyleBox OrderBox(OrderTiming timing, int margin)
    {
        var colour = OrderMark.Colour(timing);
        if (timing == OrderTiming.Planned)
        {
            var dashed = new DashedBox { Fill = Surface, Edge = colour, EdgePx = OrderEdgePx };
            dashed.SetContentMarginAll(margin);
            return dashed;
        }
        var box = Box(Surface, margin, border: true);
        box.SetBorderWidthAll(OrderEdgePx);
        box.BorderColor = colour;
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
