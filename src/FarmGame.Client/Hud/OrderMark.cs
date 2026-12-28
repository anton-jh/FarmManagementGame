using FarmGame.Client.Orders;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>When an order takes effect.</summary>
public enum OrderTiming { Now, AfterDirect, Planned }

/// <summary>How the interface shows when an order takes effect: direct orders in amber with a solid edge, planned ones in blue with a dashed edge, and an icon for each.</summary>
public static class OrderMark
{
    /// <summary>The timing of a direct order given now.</summary>
    public static OrderTiming Direct => Of(PlayerOrders.DirectPlace);

    public static OrderTiming Of(QueuePlace place) => place switch
    {
        QueuePlace.Direct { AfterOthers: false } => OrderTiming.Now,
        QueuePlace.Direct => OrderTiming.AfterDirect,
        _ => OrderTiming.Planned,
    };

    /// <summary>The timing of a step in a vehicle's queue, by its place there.</summary>
    public static OrderTiming Of(Vehicle vehicle, int place) => place >= vehicle.DirectCount ? OrderTiming.Planned : place == 0 ? OrderTiming.Now : OrderTiming.AfterDirect;

    public static Color Colour(OrderTiming timing) => timing == OrderTiming.Planned ? HudTheme.Planned : HudTheme.Direct;

    /// <param name="shownIn">What shows it, which must be in the interface already.</param>
    public static Texture2D Icon(OrderTiming timing, Control shownIn) => shownIn.GetThemeIcon(HudTheme.IconName(timing), HudTheme.OrderIcons);

    /// <inheritdoc cref="Icon(OrderTiming, Control)"/>
    public static Texture2D Icon(OrderTiming timing, Window shownIn) => shownIn.GetThemeIcon(HudTheme.IconName(timing), HudTheme.OrderIcons);
}
