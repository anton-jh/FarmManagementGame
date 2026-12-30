using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Shows one option of a menu of orders as a button. The menu says which one the pointer is on.</summary>
public sealed partial class OptionBox : PanelContainer
{
    /// <summary>What can't be chosen is hardly seen, but still there to say why.</summary>
    private static readonly Color Impossible = new(1, 1, 1, 0.35f);

    private readonly StringName _style, _pointedStyle;

    private OptionBox(OrderOption option, Control content, StringName style, StringName pointedStyle)
    {
        (Option, _style, _pointedStyle) = (option, style, pointedStyle);
        MouseFilter = MouseFilterEnum.Ignore;
        content.MouseFilter = MouseFilterEnum.Ignore;
        if (option.Problem is not null) content.Modulate = Impossible;
        AddChild(content);
        IsPointed = false;
    }

    public OrderOption Option { get; }

    /// <summary>What there is to say about it that the button doesn't say itself, or null for nothing.</summary>
    public string? Note { get; private init; }

    public bool IsPointed
    {
        set => ThemeTypeVariation = value ? _pointedStyle : _style;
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
        return new OptionBox(option.Option, content, HudTheme.Option, HudTheme.PointedOption)
        {
            Note = option.Option.Problem ?? (option.Option.Text == option.Name ? null : option.Option.Text),
        };
    }

    /// <summary>Only a picture of what it does about a job.</summary>
    /// <param name="colour">Of what the order adds.</param>
    public static OptionBox Pictured(OrderOption option, JobAction action, Color colour) =>
        new(option, new JobGlyph(action, colour), HudTheme.SmallOption, HudTheme.PointedSmallOption) { Note = option.Problem ?? option.Text };
}
