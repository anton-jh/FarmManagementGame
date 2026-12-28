using FarmGame.Client.Orders;
using FarmGame.Client.Vehicles;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>A small label beside every farmyard, and every vehicle and implement outside them, in view, joined to it by a line. Labels keep clear of each other.</summary>
public sealed partial class MapLabels : Control
{
    private const float NearPx = 34;
    private const float StepPx = 60;
    private const int DistanceSteps = 6;
    private const float SparePx = 12;

    /// <summary>Where a label may go: the direction from what it is about, tried in order.</summary>
    private static readonly (int X, int Y, float FurtherPx)[] Places =
    [
        .. from step in Enumerable.Range(0, DistanceSteps)
           from side in new[] { (X: 1, Y: -1), (X: -1, Y: -1), (X: 1, Y: 1), (X: -1, Y: 1) }
           select (side.X, side.Y, step * StepPx),
    ];

    private enum Look { Normal, Hovered, Front }

    private sealed class Entry
    {
        /// <summary>A <see cref="Vehicle"/>, <see cref="FarmyardArea"/> or <see cref="FarmImplement"/>.</summary>
        public required object Subject { get; init; }
        public required PanelContainer Panel { get; init; }
        public required Label Name { get; init; }

        /// <summary>What a vehicle is doing, or how many a farmyard has. Implements have only their name.</summary>
        public Label? State { get; init; }
        public Vector2 Anchor { get; set; }
        public float DistancePx { get; set; }
        public int Place { get; set; }
        public int ShownPercent { get; set; }
        public int? ShownParked { get; set; }
        public Activity? Shown { get; set; }
        public Forecast? ShownForecast { get; set; }
        public Look? Look { get; set; }
    }

    private readonly FarmSimulation _simulation;
    private readonly VehicleView _view;
    private readonly InfoWindows _windows;
    private readonly PlayerOrders _orders;
    private readonly Entry[] _entries;

    public MapLabels(FarmSimulation simulation, VehicleView view, InfoWindows windows, PlayerOrders orders)
    {
        _simulation = simulation;
        _view = view;
        _windows = windows;
        _orders = orders;
        MouseFilter = MouseFilterEnum.Ignore;
        // Vehicles choose their places first.
        _entries = [.. simulation.Vehicles.Select(v => NewEntry(v, v.Name, new Label())), .. simulation.Farmyards.Select(y => NewEntry(y, y.Farmyard.Name, new Label())), .. simulation.Implements.Select(i => NewEntry(i, i.Implement.Name, state: null))];
        foreach (var entry in _entries) AddChild(entry.Panel);
    }

    /// <summary>The <see cref="Vehicle"/>, <see cref="FarmyardArea"/> or <see cref="FarmImplement"/> whose label is under a screen position.</summary>
    public object? At(Vector2 screen)
    {
        foreach (var entry in _entries)
            if (entry.Panel.Visible && entry.Panel.GetGlobalRect().HasPoint(screen)) return entry.Subject;
        return null;
    }

    /// <summary>Places the labels for the camera and time of this frame.</summary>
    /// <param name="mapHeightPx">How far down the window the map can be seen.</param>
    /// <param name="hovered">What a click would select, if anything.</param>
    public void Show(Camera3D camera, float mapHeightPx, object? hovered)
    {
        var area = new Rect2(0, 0, Size.X, mapHeightPx);
        for (var i = 0; i < _entries.Length; i++)
        {
            var entry = _entries[i];
            var isOnMap = entry.Subject switch
            {
                Vehicle { ParkedIn: not null } or FarmImplement { LeftAt: null } => false,
                _ => true,
            };
            entry.Panel.Visible = isOnMap;
            if (!isOnMap) continue;
            var position = _view.MiddleOf(entry.Subject);
            entry.Anchor = camera.UnprojectPosition(position);
            entry.Panel.Visible = area.HasPoint(entry.Anchor);
            if (!entry.Panel.Visible) continue;
            var reachPx = entry.Anchor.DistanceTo(camera.UnprojectPosition(position + camera.Basis.X * VehicleModels.LengthMetres / 2));
            entry.DistancePx = Math.Max(NearPx, reachPx);
            if (entry is { Subject: Vehicle vehicle, State: { } state }) ShowState(entry, vehicle, state);
            if (entry is { Subject: FarmyardArea farmyard, State: { } parked }) ShowParked(entry, farmyard, parked);
            ShowLook(entry, entry.Subject == _windows.FrontSubject ? Look.Front : entry.Subject == hovered ? Look.Hovered : Look.Normal);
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

    private void ShowState(Entry entry, Vehicle vehicle, Label state)
    {
        var activity = vehicle.Activity;
        var work = (activity as Working)?.Pass;
        var percent = work is null ? 0 : (int)(work.Job.WorkedShareAt(_simulation.NowMs) * 100);
        var forecast = _orders.IsForecastCurrent ? _orders.Forecast : null;
        if (!ReferenceEquals(activity, entry.Shown) || percent != entry.ShownPercent || (work is not null && forecast != entry.ShownForecast))
        {
            (entry.Shown, entry.ShownPercent, entry.ShownForecast) = (activity, percent, forecast);
            state.Text = work is null ? HudText.Doing(vehicle, _simulation)
                : HudText.EndMs(vehicle, _orders) is { } endMs ? $"{percent} %, done {HudText.When(_simulation.DateAt(endMs), _simulation.DateAt(_simulation.NowMs))}"
                : $"{percent} %";
        }
    }

    private void ShowParked(Entry entry, FarmyardArea farmyard, Label state)
    {
        var count = 0;
        for (var i = 0; i < _simulation.Vehicles.Count; i++)
            if (_simulation.Vehicles[i].ParkedIn == farmyard) count++;
        if (count == entry.ShownParked) return;
        entry.ShownParked = count;
        state.Text = count switch { 0 => "No vehicles", 1 => "1 vehicle", _ => $"{count} vehicles" };
    }

    private static void ShowLook(Entry entry, Look look)
    {
        if (look == entry.Look) return;
        entry.Look = look;
        entry.Panel.ThemeTypeVariation = look switch
        {
            Look.Front => HudTheme.FrontTag,
            Look.Hovered => HudTheme.HoverTag,
            _ => HudTheme.Tag,
        };
        var colour = look == Look.Front ? HudTheme.DarkText : HudTheme.Text;
        entry.Name.AddThemeColorOverride("font_color", colour);
        entry.State?.AddThemeColorOverride("font_color", colour);
    }

    /// <summary>
    /// Keeps the label's place while it is free, so labels don't flicker between places, unless there is room to
    /// spare closer by.
    /// </summary>
    private void Place(Entry entry, int index)
    {
        var isFree = IsFree(RectAt(entry, entry.Place), index);
        for (var place = 0; place < Places.Length; place++)
        {
            if (isFree && Places[place].FurtherPx >= Places[entry.Place].FurtherPx) break;
            if (!IsFree(RectAt(entry, place).Grow(isFree ? SparePx : 0), index)) continue;
            entry.Place = place;
            break;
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

    private static Entry NewEntry(object subject, string name, Label? state)
    {
        var entry = new Entry
        {
            Subject = subject,
            Panel = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore },
            Name = new Label { Text = name, ThemeTypeVariation = state is null ? HudTheme.Muted : HudTheme.Heading },
            State = state,
        };
        var lines = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        lines.AddThemeConstantOverride("separation", 0);
        lines.AddChild(entry.Name);
        if (state is not null) lines.AddChild(state);
        entry.Panel.AddChild(lines);
        return entry;
    }
}
