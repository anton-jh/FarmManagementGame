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
/// Fields have theirs in their middle. Labels keep clear of each other.
/// </summary>
public sealed partial class MapLabels : Control
{
    private const float NearPx = 34;
    private const float StepPx = 60;
    private const int DistanceSteps = 6;
    private const float SparePx = 12;
    private const double FieldRefreshSeconds = 0.25;

    /// <summary>How wide a field has to be on screen for a label if nothing goes on there.</summary>
    private const float QuietFieldPx = 44;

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

    private sealed class Entry
    {
        /// <summary>A <see cref="Vehicle"/>, <see cref="FarmyardArea"/>, <see cref="FarmImplement"/> or <see cref="FieldPixels"/>.</summary>
        public required object Subject { get; init; }

        /// <summary>A <see cref="FieldMark"/> for a field and a <see cref="MapTag"/> for anything else.</summary>
        public required Control Label { get; init; }
        public Vector2 Anchor { get; set; }
        public float DistancePx { get; set; }
        public int Place { get; set; } = Middle + 1;
        public int? ShownParked { get; set; }
        public Activity? Shown { get; set; }
        public Forecast? ShownForecast { get; set; }
    }

    private sealed class FieldEntry
    {
        public required Entry Entry { get; init; }
        public required FieldMark Mark { get; init; }
        public required FarmField Field { get; init; }
        public required Vector3 Middle { get; init; }

        /// <summary>The side of a square as large as the field.</summary>
        public required float SideMetres { get; init; }

        /// <summary>The jobs in progress, and those of them with nobody on them.</summary>
        public IReadOnlyList<JobRing> Jobs { get; set; } = [];
        public IReadOnlyList<JobRing> AbandonedJobs { get; set; } = [];
        public int QueuedJobs { get; set; }
    }

    private readonly FarmSimulation _simulation;
    private readonly VehicleView _view;
    private readonly InfoWindows _windows;
    private readonly Selection _selection;
    private readonly PlayerOrders _orders;
    private readonly FieldEntry[] _fields;

    /// <summary>First those of the fields, in the same order.</summary>
    private readonly List<Entry> _entries;
    private int _vehicleEntries;
    private LabelLook _hoveredLook;
    private int _implementEntries;
    private readonly MapSurface _surface;
    private readonly FieldLayer _fieldLayer;

    /// <summary>The labels that have their place in this frame. The others keep clear of them.</summary>
    private readonly List<Entry> _placed = [];
    private double _untilFieldRefresh;

    public MapLabels(FarmSimulation simulation, VehicleView view, InfoWindows windows, Selection selection, PlayerOrders orders, MapSurface surface, FieldLayer fields, IReadOnlyList<PixelPoint> fieldMiddles)
    {
        _simulation = simulation;
        _view = view;
        _windows = windows;
        _selection = selection;
        _orders = orders;
        _surface = surface;
        _fieldLayer = fields;
        MouseFilter = MouseFilterEnum.Ignore;
        _fields = fields.Fields.Select((field, i) =>
        {
            var mark = new FieldMark(field.Field.Id.Value);
            return new FieldEntry
            {
                Entry = new Entry { Subject = field, Label = mark },
                Mark = mark,
                Field = simulation.Field(field.Field.Id)!,
                Middle = surface.At(fieldMiddles[i]),
                SideMetres = MathF.Sqrt(field.Pixels.PixelCount) * surface.MetresPerPixel,
            };
        }).ToArray();
        _entries = [.. _fields.Select(f => f.Entry), .. simulation.Farmyards.Select(y => new Entry { Subject = y, Label = new MapTag(y.Farmyard.Name, hasState: true) })];
        foreach (var entry in _entries) AddChild(entry.Label);
        AddNew();
    }

    /// <summary>Makes a label for everything that has come to the farm.</summary>
    private void AddNew()
    {
        for (; _vehicleEntries < _simulation.Vehicles.Count; _vehicleEntries++)
        {
            var vehicle = _simulation.Vehicles[_vehicleEntries];
            Add(new Entry { Subject = vehicle, Label = new MapTag(vehicle.Name, hasState: true) });
        }
        for (; _implementEntries < _simulation.Implements.Count; _implementEntries++)
        {
            var implement = _simulation.Implements[_implementEntries];
            Add(new Entry { Subject = implement, Label = new MapTag(implement.Implement.Name, hasState: false) });
        }

        void Add(Entry entry)
        {
            _entries.Add(entry);
            AddChild(entry.Label);
        }
    }

    /// <summary>The <see cref="Vehicle"/>, <see cref="FarmyardArea"/>, <see cref="FarmImplement"/> or <see cref="FieldPixels"/> whose label is under a screen position.</summary>
    public object? At(Vector2 screen)
    {
        foreach (var entry in _entries)
            if (entry.Label.Visible && entry.Label.GetGlobalRect().HasPoint(screen)) return entry.Subject;
        return null;
    }

    /// <summary>Places the labels for the camera and time of this frame.</summary>
    /// <param name="mapHeightPx">How far down the window the map can be seen.</param>
    /// <param name="hovered">What a click would select or something is dragged to, if anything.</param>
    /// <param name="dropTiming">When an order given by dropping something there takes effect, or null if nothing is dragged.</param>
    public void Show(MapCamera camera, float mapHeightPx, object? hovered, OrderTiming? dropTiming)
    {
        _hoveredLook = dropTiming is { } timing ? LabelLooks.Of(timing) : LabelLook.Hovered;
        var area = new Rect2(0, 0, Size.X, mapHeightPx);
        _placed.Clear();
        AddNew();
        // Fields with jobs stand still, so the others keep clear of them. Those without give way to everything.
        var central = _surface.PixelAt(camera.MapPointAt(area.GetCenter())) is var (x, y) ? _fieldLayer.FieldAt(x, y)?.Field.Id : null;
        foreach (var field in _fields)
            if (JobsShown(field, camera).Count > 0) ShowField(field, camera, area, field.Field.Pixels.Field.Id == central, hovered);
        for (var i = _fields.Length; i < _entries.Count; i++)
        {
            var entry = _entries[i];
            var isOnMap = entry.Subject switch
            {
                Vehicle or FarmImplement => _view.OnMap(entry.Subject) == entry.Subject,
                _ => true,
            };
            entry.Label.Visible = isOnMap;
            if (!isOnMap) continue;
            var position = _view.MiddleOf(entry.Subject);
            entry.Anchor = camera.UnprojectPosition(position);
            entry.Label.Visible = area.HasPoint(entry.Anchor);
            if (!entry.Label.Visible) continue;
            var reachPx = entry.Anchor.DistanceTo(camera.UnprojectPosition(position + camera.Basis.X * VehicleModels.LengthMetres / 2));
            entry.DistancePx = Math.Max(NearPx, reachPx);
            if (entry is { Subject: Vehicle vehicle, Label: MapTag tag }) ShowState(entry, vehicle, tag);
            if (entry is { Subject: FarmyardArea farmyard, Label: MapTag sign }) ShowParked(entry, farmyard, sign);
            ShowLook(entry, hovered);
            FitText(entry);
            Place(entry);
        }
        foreach (var field in _fields)
            if (JobsShown(field, camera).Count == 0) ShowField(field, camera, area, field.Field.Pixels.Field.Id == central, hovered);
        QueueRedraw();
    }

    public override void _Draw()
    {
        foreach (var entry in _entries)
        {
            if (!entry.Label.Visible) continue;
            var box = entry.Label.GetRect();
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
            field.Jobs = jobs.Select(RingOf).ToList();
            field.AbandonedJobs = field.Jobs.Where(j => j.IsAbandoned).ToList();
            field.QueuedJobs = field.Field.Jobs.Count - jobs.Count;
        }

        JobRing RingOf(FieldJob job) => new((float)job.WorkedShareAt(_simulation.NowMs), abandoned.Contains(job));
    }

    /// <summary>Close up, only jobs with nobody on them are shown.</summary>
    private static IReadOnlyList<JobRing> JobsShown(FieldEntry field, MapCamera camera) => camera.IsClosest ? field.AbandonedJobs : field.Jobs;

    /// <summary>A field where nothing goes on has a label only in its middle, and only if there is room.</summary>
    /// <param name="isCentral">Whether it is what the camera looks at. Its label then stays in view when its middle doesn't.</param>
    private void ShowField(FieldEntry field, MapCamera camera, Rect2 area, bool isCentral, object? hovered)
    {
        var entry = field.Entry;
        var jobs = JobsShown(field, camera);
        var sidePx = field.SideMetres / camera.ViewHeightMetres * Size.Y;
        entry.Label.Visible = false;
        if (jobs.Count == 0 && (camera.IsClosest || sidePx < QuietFieldPx)) return;
        entry.Anchor = camera.UnprojectPosition(field.Middle);
        if (!isCentral && !area.HasPoint(entry.Anchor)) return;

        entry.DistancePx = NearPx;
        field.Mark.Show(jobs, field.QueuedJobs);
        ShowLook(entry, hovered);
        if (isCentral)
        {
            var margin = entry.Label.Size / 2 + Vector2.One * HudTheme.Gap;
            entry.Anchor = entry.Anchor.Clamp(area.Position + margin, area.End - margin);
        }
        if (jobs.Count == 0) entry.Place = Middle;
        entry.Label.Visible = jobs.Count > 0 || IsFree(RectAt(entry, Middle));
        if (entry.Label.Visible) Place(entry);
    }

    private void ShowState(Entry entry, Vehicle vehicle, MapTag tag)
    {
        var activity = vehicle.Activity;
        var forecast = _orders.IsForecastCurrent ? _orders.Forecast : null;
        if (ReferenceEquals(activity, entry.Shown) && (activity is not Working || forecast == entry.ShownForecast)) return;
        (entry.Shown, entry.ShownForecast) = (activity, forecast);
        var doing = HudText.Doing(vehicle, _simulation);
        tag.State = activity is Working && HudText.EndMs(vehicle, _orders) is { } endMs
            ? $"{doing}, done {HudText.When(_simulation.DateAt(endMs), _simulation.DateAt(_simulation.NowMs))}"
            : doing;
    }

    private void ShowParked(Entry entry, FarmyardArea farmyard, MapTag tag)
    {
        var count = 0;
        for (var i = 0; i < _simulation.Vehicles.Count; i++)
            if (_simulation.Vehicles[i].ParkedIn == farmyard) count++;
        if (count == entry.ShownParked) return;
        entry.ShownParked = count;
        tag.State = count switch { 0 => "No vehicles", 1 => "1 vehicle", _ => $"{count} vehicles" };
    }

    private void ShowLook(Entry entry, object? hovered)
    {
        var isHovered = entry.Subject == hovered;
        ((IMapLabel)entry.Label).Look = isHovered && _hoveredLook != LabelLook.Hovered ? _hoveredLook : entry.Subject == _selection.Machine || entry.Subject == _windows.FrontPlace ? LabelLook.Front : isHovered ? LabelLook.Hovered : LabelLook.Normal;
    }

    /// <summary>The size its text needs is only known some time after the text changes.</summary>
    private static void FitText(Entry entry)
    {
        if (entry.Label.Size != entry.Label.GetCombinedMinimumSize()) entry.Label.ResetSize();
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
        entry.Label.Position = RectAt(entry, entry.Place).Position;
        _placed.Add(entry);
    }

    private bool IsFree(Rect2 rect)
    {
        foreach (var placed in _placed)
            if (placed.Label.GetRect().Intersects(rect)) return false;
        return true;
    }

    private static Rect2 RectAt(Entry entry, int place)
    {
        var (x, y, further) = Places[place];
        var size = entry.Label.Size;
        if (place == Middle) return new Rect2(entry.Anchor - size / 2, size);
        var corner = entry.Anchor + new Vector2(x, y) * (entry.DistancePx + further);
        return new Rect2(corner - new Vector2(x < 0 ? size.X : 0, y < 0 ? size.Y : 0), size);
    }
}
