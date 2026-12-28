using Godot;

namespace FarmGame.Client.Hud;

/// <summary>A menu of orders that shows when they would take effect, also when Ctrl or Shift is pressed or let go while it is open.</summary>
public sealed partial class OrderPopup(IReadOnlyList<HudMenuItem> items) : PopupMenu
{
    private OrderTiming _shown = OrderMark.ByKeys;

    public override void _Process(double delta)
    {
        if (OrderMark.ByKeys == _shown) return;
        _shown = OrderMark.ByKeys;
        HudMenu.ShowTimings(this, items);
    }
}
