using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Shows one option of a menu of orders. The menu says which one the pointer is on.</summary>
public sealed partial class OptionBox : PanelContainer
{
    /// <summary>What can't be chosen is hardly seen, but still there to say why.</summary>
    private static readonly Color Impossible = new(1, 1, 1, 0.35f);

    /// <param name="content">What is in it.</param>
    public OptionBox(OrderOption option, Control content)
    {
        Option = option;
        MouseFilter = MouseFilterEnum.Ignore;
        content.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(content);
        if (option.Problem is not null) Modulate = Impossible;
        IsPointed = false;
    }

    public OrderOption Option { get; }

    public bool IsPointed
    {
        set => ThemeTypeVariation = value ? HudTheme.PointedOption : HudTheme.Option;
    }

    /// <summary>A picture and a name.</summary>
    /// <param name="shownIn">What it will be shown in, which must be in the interface already.</param>
    public static OptionBox Named(RingOption option, Control shownIn)
    {
        var content = new HBoxContainer();
        content.AddChild(new TextureRect
        {
            Texture = MenuIcons.Of(option.Icon, shownIn),
            StretchMode = TextureRect.StretchModeEnum.KeepCentered,
            SelfModulate = option.LosesWork ? HudTheme.Alert : option.Option.Timing is { } timing ? OrderMark.Colour(timing) : HudTheme.Text,
            MouseFilter = MouseFilterEnum.Ignore,
        });
        content.AddChild(new Label { Text = option.Name, ThemeTypeVariation = option.LosesWork ? HudTheme.Problem : "" });
        return new OptionBox(option.Option, content);
    }
}
