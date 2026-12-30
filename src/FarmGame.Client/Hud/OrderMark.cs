using Godot;

namespace FarmGame.Client.Hud;

/// <summary>When an order takes effect: at once instead of everything else or before it, after everything else, or where it was put in the planning view.</summary>
public enum OrderTiming { Replace, First, Last, Planned }

/// <summary>How the interface shows when an order takes effect: amber for at once and blue for later, with an icon for each.</summary>
public static class OrderMark
{
    /// <summary>The timing of an order given outside the planning view, by the keys held now.</summary>
    public static OrderTiming ByKeys => Input.IsKeyPressed(Key.Ctrl) ? OrderTiming.First : Input.IsKeyPressed(Key.Shift) ? OrderTiming.Last : OrderTiming.Replace;

    public static Color Colour(OrderTiming timing) => timing is OrderTiming.Replace or OrderTiming.First ? HudTheme.AtOnce : HudTheme.Later;

    public static string Describe(OrderTiming timing) => timing switch
    {
        OrderTiming.Replace => "At once, instead of everything else",
        OrderTiming.First => "At once, then the rest",
        OrderTiming.Last => "After everything else",
        OrderTiming.Planned => "Where it is put in the queue",
        _ => throw new ArgumentOutOfRangeException(nameof(timing), timing, null),
    };

    /// <param name="shownIn">What shows it, which must be in the interface already.</param>
    public static Texture2D Icon(OrderTiming timing, Control shownIn) => shownIn.GetThemeIcon(HudTheme.IconName(timing), HudTheme.OrderIcons);

    /// <inheritdoc cref="Icon(OrderTiming, Control)"/>
    public static Texture2D Icon(OrderTiming timing, Window shownIn) => shownIn.GetThemeIcon(HudTheme.IconName(timing), HudTheme.OrderIcons);
}
