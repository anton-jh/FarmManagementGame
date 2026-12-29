using Godot;

namespace FarmGame.Client.Hud;

/// <summary>A menu of orders. When Ctrl or Shift is pressed or let go while it is open, it shows what can be done then. It is gone once it closes.</summary>
public sealed partial class OrderPopup : PopupMenu
{
    private readonly Vector2I _at;
    private readonly Func<IEnumerable<HudMenuItem>> _items;
    private IReadOnlyList<HudMenuItem> _shown = [];
    private OrderTiming _keys;

    /// <param name="at">Where on the screen.</param>
    /// <param name="items">Finds what can be done with the keys held then.</param>
    public OrderPopup(Vector2I at, Func<IEnumerable<HudMenuItem>> items)
    {
        (_at, _items) = (at, items);
        IndexPressed += index => _shown[(int)index].Chosen();
        PopupHide += QueueFree;
    }

    /// <summary>Opens it, unless there is nothing to do.</summary>
    public void Open()
    {
        Fill();
        if (_shown.Count > 0) ShowAtPlace();
        else QueueFree();
    }

    public override void _Process(double delta)
    {
        if (!Visible || OrderMark.ByKeys == _keys) return;
        var focused = GetFocusedItem();
        var text = focused < 0 ? null : GetItemText(focused);
        Fill();
        ShowAtPlace();
        // An item that has moved isn't under the mouse any more.
        if (text is not null && focused < _shown.Count && _shown[focused].Text == text) SetFocusedItem(focused);
    }

    private void Fill()
    {
        (_keys, _shown) = (OrderMark.ByKeys, _items().ToList());
        HudMenu.Fill(this, _shown);
        if (_shown.Count > 0) return;
        AddItem("Nothing to do then");
        SetItemDisabled(0, true);
    }

    /// <summary>As large as its items need, and moved if it doesn't fit there.</summary>
    private void ShowAtPlace() => Popup(new Rect2I(_at, Vector2I.Zero));
}
