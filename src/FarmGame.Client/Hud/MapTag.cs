using Godot;

namespace FarmGame.Client.Hud;

/// <summary>The label of a vehicle, an implement or a farmyard: its name in a box, with what goes on there below it if there is anything to say.</summary>
public sealed partial class MapTag : PanelContainer, IMapLabel
{
    private readonly Label _name;
    private readonly Label? _state;
    private LabelLook? _look;

    public MapTag(string name, bool hasState)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _name = new Label { Text = name, ThemeTypeVariation = hasState ? HudTheme.Heading : HudTheme.Muted };
        var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        lines.AddThemeConstantOverride("separation", 0);
        lines.AddChild(_name);
        if (hasState) lines.AddChild(_state = new Label());
        AddChild(lines);
    }

    public string State
    {
        set => (_state ?? throw new InvalidOperationException($"The label of {_name.Text} has only a name.")).Text = value;
    }

    public LabelLook Look
    {
        set
        {
            if (value == _look) return;
            _look = value;
            ThemeTypeVariation = value.DropTiming() is { } timing ? HudTheme.TagOf(timing) : value switch
            {
                LabelLook.Front => HudTheme.FrontTag,
                LabelLook.Hovered => HudTheme.HoverTag,
                _ => HudTheme.Tag,
            };
            var colour = value == LabelLook.Front ? HudTheme.DarkText : HudTheme.Text;
            _name.AddThemeColorOverride("font_color", colour);
            _state?.AddThemeColorOverride("font_color", colour);
        }
    }
}
