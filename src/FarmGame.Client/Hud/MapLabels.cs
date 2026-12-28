using FarmGame.Client.Camera;
using FarmGame.Client.Orders;
using FarmGame.Client.Terrain;
using FarmGame.Client.Vehicles;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// A small label beside every farmyard, and every vehicle and implement outside them, in view, joined to it by a line.
/// Fields have theirs in their middle, with the jobs in progress. Labels keep clear of each other.
/// </summary>
public sealed partial class MapLabels : Control
{
    private const float NearPx = 34;
    private const float StepPx = 60;
    private const int DistanceSteps = 6;
    private const float SparePx = 12;
    private const double FieldRefreshSeconds = 0.25;

    /// <summary>How wide a field has to be on screen for its whole name, and for a label at all if nothing goes on there.</summary>
    private const float FieldNamePx = 130, FieldNumberPx = 44;

    /// <summary>The place right on top of what a label is about, only for fields.</summary>
    private const int Middle = 0;

    /// <summary>Where a label may go: the direction from what it is about, tried in order.</summary>
    private static readonly (int X, int Y, float FurtherPx)[] Places =
    [
        (0, 0, -StepPx),
        .. from step in Enumerable.Range(0, DistanceSteps)
           from side in new[] { (X: 1, Y: -1), (X: -1, Y: -1), (X: 1, Y: 1), (X: -1, Y: 1) }
           select (side.X, side.Y, step * StepPx),
    ];

    private enum Look { Normal, Hovered, Front, DropReplace, DropFirst, DropLast, DropPlanned }

    private sealed class Entry
    {
        /// <summary>A <see cref="Vehicle"/>, <see cref="FarmyardArea"/>, <see cref="FarmImplement"/> or <see cref="FieldPixels"/>.</summary>
        public required object Subject { get; init; }
        public required PanelContainer Panel { get; init; }
        public required Label Name { get; init; }

        /// <summary>What a vehicle is doing, how many a farmyard has, or the jobs in progress on a field. Implements have only their name.</summary>
        public Label? State { get; init; }
        public Vector2 Anchor { get; set; }
        public float DistancePx { get; set; }
        public int Place { get; set; } = Middle + 1;
        public int? ShownParked { get; set; }
        public Activity? Shown { get; set; }
        public Forecast? ShownForecast { get; set; }
        public Look? Look { get; set; }

        /// <summary>Whether its state is something the player should look at.</summary>
        public bool IsAlert { get; set; }
        public bool ShownAlert { get; set; }
    }

    private sealed class FieldEntry
    {
        public required Entry Entry { get; init; }
        public required FarmField Field { get; init; }
        public required Vector3 Middle { get; init; }

        /// <summary>The side of a square as large as the field.</summary>
        public required float SideMetres { get; init; }
        public required string NumberText { get; init; }
        public string Jobs { get; set; } = "";
        public string AbandonedJobs { get; set; } = "";
    }

    private readonly FarmSimulation _simulation;
    private readonly VehicleView _view;
    private readonly InfoWindows _windows;
    private readonly PlayerOrders _orders;
    private readonly FieldEntry[] _fields;

    /// <summary>First those of the fields, in the same order.</summary>
    private readonly List<Entry> _entries;
    private int _vehicleEntries;
    private Look _hoveredLook;
    private int _implementEntries;
    private readonly MapSurface _surface;
    private readonly FieldLayer _fieldLayer;

    /// <summary>The labels that have their place in this frame. The others keep clear of them.</summary>
    private readonly List<Entry> _placed = [];
    private double _untilFieldRefresh;

    public MapLabels(FarmSimulation simulation, VehicleView view, InfoWindows windows, PlayerOrders orders, MapSurface surface, FieldLayer fields, IReadOnlyList<PixelPoint> fieldMiddles)
    {
        _simulation = simulation;
        _view = view;
        _windows = windows;
        _orders = orders;
        _surface = surface;
        _fieldLayer = fields;
        MouseFilter = MouseFilterEnum.Ignore;
        _fields = fields.Fields.Select((field, i) => new FieldEntry
        {
            Entry = NewEntry(field, field.Field.Name, new Label { Visible = false }),
            Field = simulation.Field(field.Field.Id)!,
            NumberText = field.Field.Id.Value.ToString(),
            Middle = surface.At(fieldMiddles[i]),
            SideMetres = MathF.Sqrt(field.Pixels.PixelCount) * surface.MetresPerPixel,
        }).ToArray();
        _entries = [.. _fields.Select(f => f.Entry), .. simulation.Farmyards.Select(y => NewEntry(y, y.Farmyard.Name, new Label()))];
        foreach (var entry in _entries) AddChild(entry.Panel);
        AddNew();
    }

    /// <summary>Makes a label for everything that has come to the farm.</summary>
    private void AddNew()
    {
        for (; _vehicleEntries < _simulation.Vehicles.Count; _vehicleEntries++)
        {
            var vehicle = _simulation.Vehicles[_vehicleEntries];
            Add(NewEntry(vehicle, vehicle.Name, new Label()));
        }
        for (; _implementEntries < _simulation.Implements.Count; _implementEntries++)
        {
            var implement = _simulation.Implements[_implementEntries];
            Add(NewEntry(implement, implement.Implement.Name, state: null));
        }

        void Add(Entry entry)
        {
            _entries.Add(entry);
            AddChild(entry.Panel);
        }
    }

    /// <summary>The <see cref="Vehicle"/>, <see cref="FarmyardArea"/>, <see cref="FarmImplement"/> or <see cref="FieldPixels"/> whose label is under a screen position.</summary>
    public object? At(Vector2 screen)
    {
        foreach (var entry in _entries)
            if (entry.Panel.Visible && entry.Panel.GetGlobalRect().HasPoint(screen)) return entry.Subject;
        return null;
    }

    /// <summary>Places the labels for the camera and time of this frame.</summary>
    /// <param name="mapHeightPx">How far down the window the map can be seen.</param>
    /// <param name="hovered">What a click would select or something is dragged to, if anything.</param>
    /// <param name="dropTiming">When an order given by dropping something there takes effect, or null if nothing is dragged.</param>
    public void Show(MapCamera camera, float mapHeightPx, object? hovered, OrderTiming? dropTiming)
    {
        _hoveredLook = dropTiming switch
        {
            OrderTiming.Replace => Look.DropReplace,
            OrderTiming.First => Look.DropFirst,
            OrderTiming.Last => Look.DropLast,
            OrderTiming.Planned => Look.DropPlanned,
            _ => Look.Hovered,
        };
        var area = new Rect2(0, 0, Size.X, mapHeightPx);
        _placed.Clear();
        AddNew();
        // Fields with jobs stand still, so the others keep clear of them. Those without give way to everything.
        var central = _surface.PixelAt(camera.MapPointAt(area.GetCenter())) is var (x, y) ? _fieldLayer.FieldAt(x, y)?.Field.Id : null;
        foreach (var field in _fields)
            if (JobsShown(field, camera).Length > 0) ShowField(field, camera, area, field.Field.Pixels.Field.Id == central, hovered);
        for (var i = _fields.Length; i < _entries.Count; i++)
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
            ShowLook(entry, hovered);
            FitText(entry);
            Place(entry);
        }
        foreach (var field in _fields)
            if (JobsShown(field, camera).Length == 0) ShowField(field, camera, area, field.Field.Pixels.Field.Id == central, hovered);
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

    public override void _Process(double delta)
    {
        _untilFieldRefresh -= delta;
        if (_untilFieldRefresh > 0) return;
        _untilFieldRefresh = FieldRefreshSeconds;
        var abandoned = _simulation.AbandonedJobs().ToList();
        foreach (var field in _fields)
        {
            var jobs = field.Field.Jobs.Where(j => j.IsStarted).ToList();
            field.Jobs = LinesOf(jobs);
            field.AbandonedJobs = LinesOf(jobs.Where(abandoned.Contains));
        }

        string LinesOf(IEnumerable<FieldJob> jobs) => string.Join('\n', jobs.Select(job =>
        {
            var progress = HudText.JobProgress(job, abandoned.Contains(job), _simulation);
            return job.Field.Jobs.Count == 1 ? progress : $"Job {HudText.JobNumber(job)}: {progress}";
        }));
    }

    /// <summary>Close up, only jobs with nobody on them are shown.</summary>
    private static string JobsShown(FieldEntry field, MapCamera camera) => camera.IsClosest ? field.AbandonedJobs : field.Jobs;

    /// <summary>A field where nothing goes on has a label only in its middle, and only if there is room.</summary>
    /// <param name="isCentral">Whether it is what the camera looks at. Its label then stays in view when its middle doesn't.</param>
    private void ShowField(FieldEntry field, MapCamera camera, Rect2 area, bool isCentral, object? hovered)
    {
        var entry = field.Entry;
        var jobs = JobsShown(field, camera);
        var sidePx = field.SideMetres / camera.ViewHeightMetres * Size.Y;
        entry.Panel.Visible = false;
        if (jobs.Length == 0 && (camera.IsClosest || sidePx < FieldNumberPx)) return;
        entry.Anchor = camera.UnprojectPosition(field.Middle);
        if (!isCentral && !area.HasPoint(entry.Anchor)) return;

        entry.DistancePx = NearPx;
        entry.IsAlert = field.AbandonedJobs.Length > 0;
        entry.Name.Text = sidePx < FieldNamePx ? field.NumberText : field.Field.Pixels.Field.Name;
        entry.State!.Text = jobs;
        entry.State.Visible = jobs.Length > 0;
        entry.Name.ThemeTypeVariation = jobs.Length > 0 ? HudTheme.Heading : HudTheme.Muted;
        ShowLook(entry, hovered);
        FitText(entry);
        if (isCentral)
        {
            var margin = entry.Panel.Size / 2 + Vector2.One * HudTheme.Gap;
            entry.Anchor = entry.Anchor.Clamp(area.Position + margin, area.End - margin);
        }
        if (jobs.Length == 0) entry.Place = Middle;
        entry.Panel.Visible = jobs.Length > 0 || IsFree(RectAt(entry, Middle));
        if (entry.Panel.Visible) Place(entry);
    }

    private void ShowState(Entry entry, Vehicle vehicle, Label state)
    {
        var activity = vehicle.Activity;
        var forecast = _orders.IsForecastCurrent ? _orders.Forecast : null;
        if (ReferenceEquals(activity, entry.Shown) && (activity is not Working || forecast == entry.ShownForecast)) return;
        (entry.Shown, entry.ShownForecast) = (activity, forecast);
        var doing = HudText.Doing(vehicle, _simulation);
        state.Text = activity is Working && HudText.EndMs(vehicle, _orders) is { } endMs
            ? $"{doing}, done {HudText.When(_simulation.DateAt(endMs), _simulation.DateAt(_simulation.NowMs))}"
            : doing;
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

    private void ShowLook(Entry entry, object? hovered)
    {
        var look = entry.Subject == hovered && _hoveredLook != Look.Hovered ? _hoveredLook : entry.Subject == _windows.FrontSubject ? Look.Front : entry.Subject == hovered ? Look.Hovered : Look.Normal;
        if (look == entry.Look && entry.IsAlert == entry.ShownAlert) return;
        (entry.Look, entry.ShownAlert) = (look, entry.IsAlert);
        entry.Panel.ThemeTypeVariation = look switch
        {
            Look.Front => HudTheme.FrontTag,
            Look.Hovered => HudTheme.HoverTag,
            Look.DropReplace => HudTheme.TagOf(OrderTiming.Replace),
            Look.DropFirst => HudTheme.TagOf(OrderTiming.First),
            Look.DropLast => HudTheme.TagOf(OrderTiming.Last),
            Look.DropPlanned => HudTheme.TagOf(OrderTiming.Planned),
            _ => HudTheme.Tag,
        };
        var colour = look == Look.Front ? HudTheme.DarkText : HudTheme.Text;
        entry.Name.AddThemeColorOverride("font_color", colour);
        entry.State?.AddThemeColorOverride("font_color", entry.IsAlert && look != Look.Front ? HudTheme.Alert : colour);
    }

    /// <summary>The size its text needs is only known some time after the text changes.</summary>
    private static void FitText(Entry entry)
    {
        if (entry.Panel.Size != entry.Panel.GetCombinedMinimumSize()) entry.Panel.ResetSize();
    }

    /// <summary>
    /// Keeps the label's place while it is free, so labels don't flicker between places, unless there is room to
    /// spare closer by.
    /// </summary>
    private void Place(Entry entry)
    {
        var isFree = IsFree(RectAt(entry, entry.Place));
        for (var place = entry.Subject is FieldPixels ? Middle : Middle + 1; place < Places.Length; place++)
        {
            if (isFree && Places[place].FurtherPx >= Places[entry.Place].FurtherPx) break;
            if (!IsFree(RectAt(entry, place).Grow(isFree ? SparePx : 0))) continue;
            entry.Place = place;
            break;
        }
        entry.Panel.Position = RectAt(entry, entry.Place).Position;
        _placed.Add(entry);
    }

    private bool IsFree(Rect2 rect)
    {
        foreach (var placed in _placed)
            if (placed.Panel.GetRect().Intersects(rect)) return false;
        return true;
    }

    private static Rect2 RectAt(Entry entry, int place)
    {
        var (x, y, further) = Places[place];
        var size = entry.Panel.Size;
        if (place == Middle) return new Rect2(entry.Anchor - size / 2, size);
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
