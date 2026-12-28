using Godot;

namespace FarmGame.Client.Hud;

/// <summary>A menu of orders that shows when they would take effect, also when Shift is pressed or let go while it is open.</summary>
public sealed partial class OrderPopup(IReadOnlyList<HudMenuItem> items) : PopupMenu
{
    private OrderTiming _shownDirect = OrderMark.Direct;

    public override void _Process(double delta)
    {
        if (OrderMark.Direct == _shownDirect) return;
        _shownDirect = OrderMark.Direct;
        HudMenu.ShowTimings(this, items);
    }
}
