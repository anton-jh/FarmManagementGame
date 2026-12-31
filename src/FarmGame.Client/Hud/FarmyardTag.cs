using Godot;

namespace FarmGame.Client.Hud;

/// <summary>The label of a farmyard: its name in a box, with what is there below it.</summary>
public sealed partial class FarmyardTag : PanelContainer, IMapLabel
{
    private readonly Label _name;
    private readonly Label _state = new();
    private LabelLook? _look;

    public FarmyardTag(string name)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        _name = new Label { Text = name, ThemeTypeVariation = HudTheme.Heading };
        var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        lines.AddThemeConstantOverride("separation", 0);
        lines.AddChild(_name);
        lines.AddChild(_state);
        AddChild(lines);
    }

    public string State
    {
        set => _state.Text = value;
    }

    public LabelLook Look
    {
        set
        {
            if (value == _look) return;
            _look = value;
            ThemeTypeVariation = value.TagStyle();
            foreach (var line in new[] { _name, _state }) line.AddThemeColorOverride("font_color", value.TextColour());
        }
    }
}
