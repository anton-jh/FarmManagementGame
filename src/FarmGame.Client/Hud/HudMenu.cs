using Godot;

namespace FarmGame.Client.Hud;

/// <param name="Timing">When the order takes effect. Null for something that adds nothing to a queue.</param>
/// <param name="IsChecked">Null for an item without a check mark.</param>
public sealed record HudMenuItem(string Text, Action Chosen, OrderTiming? Timing = null, bool? IsChecked = null);

/// <summary>Lists of things to do, and buttons that open one, whose items are found then. An item always does what it said when it was shown.</summary>
public static class HudMenu
{
    public static MenuButton Create(string text, string tooltip, Func<IEnumerable<HudMenuItem>> items)
    {
        var menu = new MenuButton { Text = text, TooltipText = tooltip, Flat = false, FocusMode = Control.FocusModeEnum.None };
        IReadOnlyList<HudMenuItem> shown = [];
        menu.AboutToPopup += () => Fill(menu.GetPopup(), shown = items().ToList());
        menu.GetPopup().IndexPressed += index => shown[(int)index].Chosen();
        return menu;
    }

    /// <summary>Opens a list at a place on the screen. It is gone once it closes.</summary>
    public static void Open(Control owner, Vector2 at, IReadOnlyList<HudMenuItem> items)
    {
        var popup = new PopupMenu();
        popup.IndexPressed += index => items[(int)index].Chosen();
        popup.PopupHide += popup.QueueFree;
        owner.AddChild(popup);
        Fill(popup, items);
        popup.Popup(new Rect2I((Vector2I)at, Vector2I.Zero));
    }

    private static void Fill(PopupMenu popup, IReadOnlyList<HudMenuItem> items)
    {
        popup.Clear();
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i].IsChecked is not { } isChecked)
            {
                popup.AddItem(items[i].Text);
                continue;
            }
            popup.AddCheckItem(items[i].Text);
            popup.SetItemChecked(i, isChecked);
        }
        ShowTimings(popup, items);
    }

    /// <summary>Shows for every item when it takes effect. The edge is that of the first that does.</summary>
    private static void ShowTimings(PopupMenu popup, IReadOnlyList<HudMenuItem> items)
    {
        popup.ThemeTypeVariation = items.FirstOrDefault(i => i.Timing is not null)?.Timing is { } first ? HudTheme.MenuOf(first) : "";
        for (var i = 0; i < items.Count; i++)
            if (items[i].Timing is { } timing) popup.SetItemIcon(i, OrderMark.Icon(timing, popup));
    }
}
