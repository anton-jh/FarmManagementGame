using FarmGame.Client.Orders;
using FarmGame.Client.Vehicles;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>A small label beside every vehicle in view, joined to it by a line. Labels keep clear of each other.</summary>
public sealed partial class VehicleLabels : Control
{
    private const float NearPx = 34;
    private const float MoreWhenFarPx = 60;

    /// <summary>Where a label may go: the direction from its vehicle, tried in order.</summary>
    private static readonly (int X, int Y, float FurtherPx)[] Places =
        [(1, -1, 0), (-1, -1, 0), (1, 1, 0), (-1, 1, 0), (1, -1, MoreWhenFarPx), (-1, -1, MoreWhenFarPx), (1, 1, MoreWhenFarPx), (-1, 1, MoreWhenFarPx)];

    private sealed class Entry
    {
        public required Vehicle Vehicle { get; init; }
        public required PanelContainer Panel { get; init; }
        public required Label Name { get; init; }
        public required Label State { get; init; }
        public Vector2 Anchor { get; set; }
        public float DistancePx { get; set; }
        public int Place { get; set; }
        public int ShownPercent { get; set; }
        public Activity? Shown { get; set; }
        public Forecast? ShownForecast { get; set; }
        public bool? IsFront { get; set; }
    }

    private readonly FarmSimulation _simulation;
    private readonly VehicleView _view;
    private readonly InfoWindows _windows;
    private readonly PlayerOrders _orders;
    private readonly Entry[] _entries;

    public VehicleLabels(FarmSimulation simulation, VehicleView view, InfoWindows windows, PlayerOrders orders)
    {
        _simulation = simulation;
        _view = view;
        _windows = windows;
        _orders = orders;
        MouseFilter = MouseFilterEnum.Ignore;
        _entries = simulation.Vehicles.Select(NewEntry).ToArray();
        foreach (var entry in _entries) AddChild(entry.Panel);
    }

    /// <summary>The vehicle whose label is under a screen position.</summary>
    public Vehicle? At(Vector2 screen)
    {
        foreach (var entry in _entries)
            if (entry.Panel.Visible && entry.Panel.GetGlobalRect().HasPoint(screen)) return entry.Vehicle;
        return null;
    }

    /// <summary>Places the labels for the camera and time of this frame.</summary>
    /// <param name="mapHeightPx">How far down the window the map can be seen.</param>
    public void Show(Camera3D camera, float mapHeightPx)
    {
        var area = new Rect2(0, 0, Size.X, mapHeightPx);
        for (var i = 0; i < _entries.Length; i++)
        {
            var entry = _entries[i];
            entry.Anchor = camera.UnprojectPosition(_view.PositionOf(i));
            entry.DistancePx = Math.Max(NearPx, _view.ReachPx(camera, i));
            entry.Panel.Visible = area.HasPoint(entry.Anchor);
            if (!entry.Panel.Visible) continue;
            ShowState(entry);
            // The size its text needs is only known some time after the text changes.
            if (entry.Panel.Size != entry.Panel.GetCombinedMinimumSize()) entry.Panel.ResetSize();
            Place(entry, i);
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var entry in _entries)
        {
            if (!entry.Panel.Visible) continue;
            var box = entry.Panel.GetRect();
            DrawLine(entry.Anchor, entry.Anchor.Clamp(box.Position, box.End), HudTheme.Light, 1.5f, true);
        }
    }

    private void ShowState(Entry entry)
    {
        var activity = entry.Vehicle.Activity;
        var working = activity as Working;
        var percent = working is null ? 0 : (int)(working.Pass.Job.WorkedShareAt(_simulation.NowMs) * 100);
        var forecast = _orders.IsForecastCurrent ? _orders.Forecast : null;
        if (!ReferenceEquals(activity, entry.Shown) || percent != entry.ShownPercent || (working is not null && forecast != entry.ShownForecast))
        {
            (entry.Shown, entry.ShownPercent, entry.ShownForecast) = (activity, percent, forecast);
            entry.State.Text = working is null ? HudText.Doing(entry.Vehicle, _simulation)
                : HudText.EndMs(entry.Vehicle, _orders) is { } endMs ? $"{percent} %, done {HudText.When(_simulation.DateAt(endMs), _simulation.DateAt(_simulation.NowMs))}"
                : $"{percent} %";
        }

        var isFront = entry.Vehicle == _windows.FrontVehicle;
        if (isFront == entry.IsFront) return;
        entry.IsFront = isFront;
        entry.Panel.ThemeTypeVariation = isFront ? HudTheme.FrontTag : HudTheme.Tag;
        foreach (var label in (ReadOnlySpan<Label>)[entry.Name, entry.State])
            label.AddThemeColorOverride("font_color", isFront ? HudTheme.DarkText : HudTheme.Text);
    }

    /// <summary>Keeps the label's place while it is free, so labels don't flicker between places.</summary>
    private void Place(Entry entry, int index)
    {
        if (!IsFree(RectAt(entry, entry.Place), index))
        {
            for (var place = 0; place < Places.Length; place++)
            {
                if (!IsFree(RectAt(entry, place), index)) continue;
                entry.Place = place;
                break;
            }
        }
        entry.Panel.Position = RectAt(entry, entry.Place).Position;
    }

    private bool IsFree(Rect2 rect, int index)
    {
        for (var i = 0; i < index; i++)
            if (_entries[i].Panel.Visible && _entries[i].Panel.GetRect().Intersects(rect)) return false;
        return true;
    }

    private static Rect2 RectAt(Entry entry, int place)
    {
        var (x, y, further) = Places[place];
        var size = entry.Panel.Size;
        var corner = entry.Anchor + new Vector2(x, y) * (entry.DistancePx + further);
        return new Rect2(corner - new Vector2(x < 0 ? size.X : 0, y < 0 ? size.Y : 0), size);
    }

    private static Entry NewEntry(Vehicle vehicle)
    {
        var entry = new Entry
        {
            Vehicle = vehicle,
            Panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore },
            Name = new Label { Text = vehicle.Name, ThemeTypeVariation = HudTheme.Heading },
            State = new Label(),
        };
        var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        lines.AddThemeConstantOverride("separation", 0);
        lines.AddChild(entry.Name);
        lines.AddChild(entry.State);
        entry.Panel.AddChild(lines);
        return entry;
    }
}
