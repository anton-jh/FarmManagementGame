using Godot;

namespace FarmGame.Client.Hud;

/// <param name="IsChecked">Null for an item without a check mark.</param>
public sealed record HudMenuItem(string Text, Action Chosen, bool? IsChecked = null);

/// <summary>Menus whose items are found when they open. An item always does what it said when it was shown.</summary>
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

    /// <summary>Opens a menu at a place on the screen, which is gone once it closes.</summary>
    public static void Open(Node owner, Vector2 at, IReadOnlyList<HudMenuItem> items)
    {
        var popup = new PopupMenu();
        owner.AddChild(popup);
        Fill(popup, items);
        popup.IndexPressed += index => items[(int)index].Chosen();
        popup.PopupHide += popup.QueueFree;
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
    }
}
