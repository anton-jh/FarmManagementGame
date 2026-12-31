using Godot;

namespace FarmGame.Client.Hud;

/// <summary>How a label on the map stands out: what it is about is under the pointer, is selected or has the front window, or is what something is dragged to.</summary>
public enum LabelLook { Normal, Hovered, Front, DropReplace, DropFirst, DropLast, DropPlanned }

/// <summary>A label on the map, which is a control.</summary>
public interface IMapLabel
{
    LabelLook Look { set; }
}

public static class LabelLooks
{
    public static LabelLook Of(OrderTiming dropTiming) => dropTiming switch
    {
        OrderTiming.Replace => LabelLook.DropReplace,
        OrderTiming.First => LabelLook.DropFirst,
        OrderTiming.Last => LabelLook.DropLast,
        OrderTiming.Planned => LabelLook.DropPlanned,
        _ => throw new ArgumentOutOfRangeException(nameof(dropTiming), dropTiming, null),
    };

    /// <summary>The style of the panel of a label with this look.</summary>
    public static StringName TagStyle(this LabelLook look) => look.DropTiming() is { } timing ? HudTheme.TagOf(timing) : look switch
    {
        LabelLook.Front => HudTheme.FrontTag,
        LabelLook.Hovered => HudTheme.HoverTag,
        _ => HudTheme.Tag,
    };

    /// <summary>The colour of text on that panel.</summary>
    public static Color TextColour(this LabelLook look) => look == LabelLook.Front ? HudTheme.DarkText : HudTheme.Text;

    /// <summary>The timing of the order that dropping would give, or null if nothing is dragged there.</summary>
    public static OrderTiming? DropTiming(this LabelLook look) => look switch
    {
        LabelLook.DropReplace => OrderTiming.Replace,
        LabelLook.DropFirst => OrderTiming.First,
        LabelLook.DropLast => OrderTiming.Last,
        LabelLook.DropPlanned => OrderTiming.Planned,
        _ => null,
    };
}
