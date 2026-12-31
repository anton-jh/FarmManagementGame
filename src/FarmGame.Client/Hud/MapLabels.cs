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
    private const double FieldRefreshSeconds = 0.25;
    private const float FadeSeconds = 0.2f;

    /// <summary>The line to a machine is gone when the machine is too fast on the screen to follow, and starts to fade at a lower speed.</summary>
    private const float LineFadesPxPerSecond = 400, LineGonePxPerSecond = 1500;

    /// <summary>How wide a field has to be on screen for a label if nothing goes on there.</summary>
    private const float QuietFieldPx = 44;

    /// <summary>The label of a <see cref="Vehicle"/> or a <see cref="FarmImplement"/>.</summary>
    private sealed class MachineEntry
    {
        public required PlacedLabel Label { get; init; }
        public required MachineTag Tag { get; init; }

        /// <summary>What the label is placed around, instead of the machine itself.</summary>
        public CalmPosition Position { get; } = new();
        public bool IsOnMap { get; set; }

        /// <summary>From 0 to 1. It fades when the machine comes or goes.</summary>
        public float Opacity { get; set; }

        /// <summary>Where the machine itself is on the screen.</summary>
        public Vector2 MachinePx { get; set; }
        public float LineOpacity { get; set; }
        public Activity? Shown { get; set; }
        public Forecast? ShownForecast { get; set; }
    }

    private sealed class FarmyardEntry
    {
        public required PlacedLabel Label { get; init; }
        public required FarmyardTag Tag { get; init; }
        public required FarmyardArea Farmyard { get; init; }
        public int? ShownParked { get; set; }
    }

    private sealed class FieldEntry
    {
        public required PlacedLabel Label { get; init; }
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
    private readonly FarmyardEntry[] _farmyards;
    private readonly List<MachineEntry> _machines = [];
    private int _vehicleEntries;
    private int _implementEntries;
    private LabelLook _hoveredLook;
    private readonly MapSurface _surface;
    private readonly FieldLayer _fieldLayer;

    /// <summary>The labels that have their place in this frame. The others keep clear of them.</summary>
    private readonly List<PlacedLabel> _placed = [];
    private (object? Selected, object? Hovered) _inFront;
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
                Label = new PlacedLabel { Subject = field, Control = mark, CanBeInMiddle = true, DistancePx = NearPx },
                Mark = mark,
                Field = simulation.Field(field.Field.Id)!,
                Middle = surface.At(fieldMiddles[i]),
                SideMetres = MathF.Sqrt(field.Pixels.PixelCount) * surface.MetresPerPixel,
            };
        }).ToArray();
        _farmyards = simulation.Farmyards.Select(farmyard =>
        {
            var tag = new FarmyardTag(farmyard.Farmyard.Name);
            return new FarmyardEntry { Label = new PlacedLabel { Subject = farmyard, Control = tag }, Tag = tag, Farmyard = farmyard };
        }).ToArray();
        foreach (var field in _fields) AddChild(field.Mark);
        foreach (var farmyard in _farmyards) AddChild(farmyard.Tag);
    }

    /// <summary>Makes a label for everything that has come to the farm.</summary>
    private void AddNew()
    {
        for (; _vehicleEntries < _simulation.Vehicles.Count; _vehicleEntries++)
        {
            var vehicle = _simulation.Vehicles[_vehicleEntries];
            Add(vehicle, new MachineTag(_view.Models, vehicle));
        }
        for (; _implementEntries < _simulation.Implements.Count; _implementEntries++)
        {
            var implement = _simulation.Implements[_implementEntries];
            Add(implement, new MachineTag(_view.Models, implement));
        }

        void Add(object machine, MachineTag tag)
        {
            _machines.Add(new MachineEntry { Label = new PlacedLabel { Subject = machine, Control = tag }, Tag = tag });
            AddChild(tag);
        }
    }

    /// <summary>The <see cref="Vehicle"/>, <see cref="FarmyardArea"/>, <see cref="FarmImplement"/> or <see cref="FieldPixels"/> whose label is under a screen position.</summary>
    public object? At(Vector2 screen)
    {
        PlacedLabel? front = null;
        foreach (var machine in _machines)
            if (machine.IsOnMap) Consider(machine.Label);
        foreach (var farmyard in _farmyards) Consider(farmyard.Label);
        foreach (var field in _fields) Consider(field.Label);
        return front?.Subject;

        void Consider(PlacedLabel label)
        {
            if (label.Control.Visible && label.Control.GetGlobalRect().HasPoint(screen) && (front is null || label.Control.GetIndex() > front.Control.GetIndex())) front = label;
        }
    }

    /// <summary>Places the labels for the camera and time of this frame.</summary>
    /// <param name="mapHeightPx">How far down the window the map can be seen.</param>
    /// <param name="hovered">What a click would select or something is dragged to, if anything.</param>
    /// <param name="dropTiming">When an order given by dropping something there takes effect, or null if nothing is dragged.</param>
    /// <param name="gameSpeed">Simulated seconds per real second.</param>
    /// <param name="realSeconds">Since the last frame.</param>
    public void Show(MapCamera camera, float mapHeightPx, object? hovered, OrderTiming? dropTiming, int gameSpeed, float realSeconds)
    {
        _hoveredLook = dropTiming is { } timing ? LabelLooks.Of(timing) : LabelLook.Hovered;
        var area = new Rect2(0, 0, Size.X, mapHeightPx);
        _placed.Clear();
        AddNew();
        // Fields with jobs stand still, so the others keep clear of them. Those without give way to everything.
        var central = _surface.PixelAt(camera.MapPointAt(area.GetCenter())) is var (x, y) ? _fieldLayer.FieldAt(x, y)?.Field.Id : null;
        foreach (var field in _fields)
            if (JobsShown(field, camera).Count > 0) ShowField(field, camera, area, field.Field.Pixels.Field.Id == central, hovered, realSeconds);
        foreach (var farmyard in _farmyards) ShowFarmyard(farmyard, camera, area, hovered, realSeconds);
        foreach (var machine in _machines) ShowMachine(machine, camera, area, hovered, gameSpeed, realSeconds);
        foreach (var field in _fields)
            if (JobsShown(field, camera).Count == 0) ShowField(field, camera, area, field.Field.Pixels.Field.Id == central, hovered, realSeconds);
        // What stands out covers the others, and what the pointer is on covers all.
        if (_inFront != (_selection.Machine, hovered))
        {
            _inFront = (_selection.Machine, hovered);
            BringToFront(_selection.Machine);
            BringToFront(hovered);
        }
        QueueRedraw();
    }

    private void BringToFront(object? machine)
    {
        if (machine is not (Vehicle or FarmImplement)) return;
        foreach (var entry in _machines)
            if (entry.Label.Subject == machine) MoveChild(entry.Tag, -1);
    }

    public override void _Draw()
    {
        foreach (var field in _fields) DrawLineTo(field.Label, field.Label.Anchor, 1);
        foreach (var farmyard in _farmyards) DrawLineTo(farmyard.Label, farmyard.Label.Anchor, 1);
        foreach (var machine in _machines) DrawLineTo(machine.Label, machine.MachinePx, machine.LineOpacity);

        void DrawLineTo(PlacedLabel label, Vector2 from, float opacity)
        {
            if (!label.Control.Visible || opacity <= 0) return;
            var box = label.Control.GetRect();
            DrawLine(from, from.Clamp(box.Position, box.End), new Color(HudTheme.Light, opacity), 1.5f, true);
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
    private void ShowField(FieldEntry field, MapCamera camera, Rect2 area, bool isCentral, object? hovered, float realSeconds)
    {
        var label = field.Label;
        var jobs = JobsShown(field, camera);
        var isTooSmall = jobs.Count == 0 && (camera.IsClosest || field.SideMetres * PxPerMetre(camera) < QuietFieldPx);
        label.Anchor = camera.UnprojectPosition(field.Middle);
        if (isTooSmall || !isCentral && !area.HasPoint(label.Anchor))
        {
            label.Hide();
            return;
        }

        field.Mark.Show(jobs, field.QueuedJobs);
        field.Mark.Look = LookOf(field.Label.Subject, hovered);
        label.Fit(keepsRoom: false);
        if (isCentral)
        {
            var margin = field.Mark.Size / 2 + Vector2.One * HudTheme.Gap;
            label.Anchor = label.Anchor.Clamp(area.Position + margin, area.End - margin);
        }
        if (jobs.Count == 0) label.Place = PlacedLabel.Middle;
        if (jobs.Count > 0 || label.FitsInMiddle(_placed)) Place(label, realSeconds);
        else label.Hide();
    }

    private void ShowFarmyard(FarmyardEntry entry, MapCamera camera, Rect2 area, object? hovered, float realSeconds)
    {
        var position = _view.MiddleOf(entry.Farmyard);
        entry.Label.Anchor = camera.UnprojectPosition(position);
        if (!area.HasPoint(entry.Label.Anchor))
        {
            entry.Label.Hide();
            return;
        }
        entry.Label.DistancePx = DistanceFrom(position, camera);
        ShowParked(entry);
        entry.Tag.Look = LookOf(entry.Farmyard, hovered);
        entry.Label.Fit(keepsRoom: false);
        Place(entry.Label, realSeconds);
    }

    private void ShowMachine(MachineEntry entry, MapCamera camera, Rect2 area, object? hovered, int gameSpeed, float realSeconds)
    {
        var machine = entry.Label.Subject;
        entry.IsOnMap = _view.OnMap(machine) == machine;
        entry.Opacity = Mathf.MoveToward(entry.Opacity, entry.IsOnMap ? 1 : 0, realSeconds / FadeSeconds);
        entry.LineOpacity = 0;
        if (!entry.IsOnMap && entry.Opacity == 0)
        {
            entry.Position.Forget();
            entry.Label.Hide();
            return;
        }

        // While it fades away, it stays where it was.
        var pxPerMetre = PxPerMetre(camera);
        if (entry.IsOnMap)
        {
            var position = _view.MiddleOf(machine);
            entry.Position.Follow(position, gameSpeed, realSeconds);
            entry.MachinePx = camera.UnprojectPosition(position);
            entry.LineOpacity = entry.Opacity * (1 - Mathf.Clamp(Mathf.InverseLerp(LineFadesPxPerSecond, LineGonePxPerSecond, entry.Position.MetresPerSecond * pxPerMetre), 0, 1));
        }
        entry.Label.Anchor = camera.UnprojectPosition(entry.Position.Metres);
        if (!area.HasPoint(entry.Label.Anchor))
        {
            entry.LineOpacity = 0;
            entry.Label.Hide();
            return;
        }

        entry.Label.DistancePx = DistanceFrom(entry.Position.Metres, camera);
        var look = entry.IsOnMap ? LookOf(machine, hovered) : LabelLook.Normal;
        if (entry.IsOnMap)
        {
            // Close up, the machine itself says more than its picture.
            entry.Tag.HasPicture = _view.LengthOf(machine) * pxPerMetre < entry.Tag.PictureWidthPx;
            if (machine is Vehicle vehicle) ShowState(entry, vehicle);
        }
        entry.Tag.Look = look;
        entry.Tag.Modulate = new Color(Colors.White, entry.Opacity);
        entry.Label.Fit(keepsRoom: look is not (LabelLook.Normal or LabelLook.Front));
        Place(entry.Label, realSeconds);
    }

    private void ShowState(MachineEntry entry, Vehicle vehicle)
    {
        entry.Tag.ShowMounted(vehicle);
        var activity = vehicle.Activity;
        var forecast = _orders.IsForecastCurrent ? _orders.Forecast : null;
        if (ReferenceEquals(activity, entry.Shown) && (activity is not (Working or Standing) || forecast == entry.ShownForecast)) return;
        (entry.Shown, entry.ShownForecast) = (activity, forecast);
        var doing = HudText.Doing(vehicle, _simulation);
        entry.Tag.ShowState(ActivityMark.Of(vehicle, _orders), activity is Working && HudText.EndMs(vehicle, _orders) is { } endMs
            ? $"{doing}, done {HudText.When(_simulation.DateAt(endMs), _simulation.DateAt(_simulation.NowMs))}"
            : doing);
    }

    private void ShowParked(FarmyardEntry entry)
    {
        var count = 0;
        for (var i = 0; i < _simulation.Vehicles.Count; i++)
            if (_simulation.Vehicles[i].ParkedIn == entry.Farmyard) count++;
        if (count == entry.ShownParked) return;
        entry.ShownParked = count;
        entry.Tag.State = count switch { 0 => "No vehicles", 1 => "1 vehicle", _ => $"{count} vehicles" };
    }

    private LabelLook LookOf(object subject, object? hovered)
    {
        var isHovered = subject == hovered;
        return isHovered && _hoveredLook != LabelLook.Hovered ? _hoveredLook : subject == _selection.Machine || subject == _windows.FrontPlace ? LabelLook.Front : isHovered ? LabelLook.Hovered : LabelLook.Normal;
    }

    private void Place(PlacedLabel label, float realSeconds)
    {
        label.Show(_placed, realSeconds);
        _placed.Add(label);
    }

    private float PxPerMetre(MapCamera camera) => Size.Y / camera.ViewHeightMetres;

    /// <summary>Far enough for a label not to cover a vehicle there.</summary>
    private static float DistanceFrom(Vector3 position, MapCamera camera) =>
        Math.Max(NearPx, camera.UnprojectPosition(position).DistanceTo(camera.UnprojectPosition(position + camera.Basis.X * VehicleModels.LengthMetres / 2)));
}
