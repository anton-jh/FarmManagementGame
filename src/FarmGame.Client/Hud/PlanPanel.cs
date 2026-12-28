using FarmGame.Client.Orders;
using FarmGame.Client.Vehicles;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// The planning view's side: how the selected vehicle is after the selected step, its queue, and what can be added
/// there. Without a selected step, that is the end of its plan.
/// </summary>
public sealed partial class PlanPanel : PanelContainer
{
    private const float WidthPx = 440;
    private const double RefreshSeconds = 0.25;
    private static readonly Vector2I PictureSizePx = new(290, 130);

    private readonly FarmSimulation _simulation;
    private readonly PlayerOrders _orders;
    private readonly Planning _planning;
    private readonly FieldLayer _fields;
    private readonly MachinePreview _picture;
    private readonly Label _title = new() { ThemeTypeVariation = HudTheme.Title };
    private readonly Label _when = new() { ThemeTypeVariation = HudTheme.Muted, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
    private readonly InfoRows _state = new();
    private readonly QueueRows<StepId> _queue;
    private readonly Label _empty = new() { Text = "Nothing", ThemeTypeVariation = HudTheme.Muted };
    private readonly Label _addHeading = new() { ThemeTypeVariation = HudTheme.Heading, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
    private readonly Button _addEmpty;
    private readonly TimeChooser _waitUntil;
    private double _untilRefresh;

    public PlanPanel(FarmSimulation simulation, PlayerOrders orders, Planning planning, MachineModels models, FieldLayer fields)
    {
        (_simulation, _orders, _planning, _fields) = (simulation, orders, planning, fields);
        CustomMinimumSize = new Vector2(WidthPx, 0);
        var content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Reserve };
        scroll.AddChild(content);
        AddChild(scroll);

        _picture = new MachinePreview(models, PictureSizePx);
        _queue = new QueueRows<StepId>(Move, step => Give(v => new RemoveStep(v.Id, step)), (step, implement) => Give(v => new SwitchImplement(v.Id, step, implement.Id, implement.IsOn)));
        var buttons = new HFlowContainer();
        buttons.AddChild(HudMenu.Create("Attach", "", ToAttach));
        buttons.AddChild(HudMenu.Create("Detach", "In the farmyard", ToDetach));
        buttons.AddChild(NewButton("Drive to farmyard", () => Add(v => new AddDriveToFarmyard(v.Id))));
        buttons.AddChild(_addEmpty = NewButton("Empty at farmyard", () => Add(v => new AddEmptyAtFarmyard(v.Id))));
        buttons.AddChild(HudMenu.Create("Wait", "", ToWaitFor));
        _waitUntil = new TimeChooser(simulation, untilMs => Add(v => new AddWaitUntil(v.Id, untilMs)));
        foreach (var part in (ReadOnlySpan<Control>)
                 [
                     _title, _when, _picture, _state, new Label { Text = "Queue", ThemeTypeVariation = HudTheme.Heading }, _queue.Control, _empty, _addHeading, buttons, _waitUntil,
                     new Label { Text = "Drag fields and implements into a row", ThemeTypeVariation = HudTheme.Muted },
                 ])
            content.AddChild(part);

        planning.Changed += Refresh;
        orders.Given += _ => Refresh();
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || (_untilRefresh -= delta) > 0) return;
        Refresh();
    }

    /// <summary>The place in the queue of the selected step, or null for the end of the plan.</summary>
    private int? SelectedPlace(Vehicle vehicle)
    {
        for (var i = 0; i < vehicle.Steps.Count; i++)
            if (vehicle.Steps[i].Id == _planning.Step) return i;
        return null;
    }

    /// <summary>Right behind the selected step. The plan starts behind all direct orders.</summary>
    private QueuePlace.InPlan PlaceToAdd(Vehicle vehicle) => SelectedPlace(vehicle) is { } place ? new QueuePlace.InPlan(Math.Max(0, place + 1 - vehicle.DirectCount)) : QueuePlace.EndOfPlan;

    private MountedImplements MountedThere(Vehicle vehicle) => vehicle.MountedBefore(vehicle.DirectCount + (PlaceToAdd(vehicle).Position ?? vehicle.PlanCount));

    private void Refresh()
    {
        _untilRefresh = RefreshSeconds;
        if (!_planning.IsOpen || _planning.Vehicle is not { } vehicle) return;
        _title.Text = vehicle.Name;
        ShowState(vehicle);

        var selected = SelectedPlace(vehicle);
        _empty.Visible = vehicle.Steps.Count == 0;
        _queue.Show(vehicle.Steps.Count, i =>
        {
            var step = vehicle.Steps[i];
            var (time, isAlert) = HudText.StepTime(step, vehicle, _orders, _simulation);
            var isPlanned = i >= vehicle.DirectCount;
            return new QueueRow<StepId>(step.Id, HudText.Name(vehicle, i, _simulation), time, isAlert, isPlanned && i > vehicle.DirectCount, isPlanned && i < vehicle.Steps.Count - 1, Switches(vehicle, i));
        });

        _addHeading.Text = selected is { } place ? $"Add after {HudText.Name(vehicle.Steps[place], _simulation)}" : "Add at the end";
        _addEmpty.Visible = vehicle.Tank is not null || HasTrailer(vehicle);
        _waitUntil.Refresh();
    }

    private void ShowState(Vehicle vehicle)
    {
        _state.Begin();
        if (_orders.Forecast is { } forecast && forecast.AtStart(vehicle.Id) is { } atStart)
        {
            var entries = forecast.Of(vehicle.Id);
            var selected = SelectedPlace(vehicle) is { } place ? vehicle.Steps[place] : null;
            var last = selected is null ? entries.LastOrDefault() : entries.LastOrDefault(e => e.Step?.Id == selected.Id);
            var after = last?.After ?? atStart;
            var name = selected is null ? "its plan" : HudText.Name(selected, _simulation);
            _when.Text = last switch
            {
                null when selected is null => "Now",
                null => $"The forecast never gets to {name}",
                { EndMs: { } endMs } => $"After {name}, {HudText.DateTime(_simulation.DateAt(endMs))}",
                _ => $"No end in sight for {name}",
            };
            _picture.Show(vehicle, after.Mounted);
            _state.Add("Implements", after.Mounted.Items.Count == 0 ? "None" : HudText.Names(after.Mounted.Items));
            if (vehicle.Tank is not null || after.Mounted.Items.Any(i => i.Implement.Tank is not null)) _state.Add("Grain", HudText.Tonnes(after.GrainGrams));
            // Turning at its end, a vehicle can be a little outside the field.
            _state.Add("Place", last is { Kind: ForecastKind.Work, Step: WorkField work } ? _simulation.Field(work.Field)!.Pixels.Field.Name : PlaceName(after.Pose));
        }
        _state.End();
    }

    private string PlaceName(VehiclePose pose) =>
        _simulation.FarmyardAt(pose.XPx, pose.YPx)?.Farmyard.Name ?? _fields.FieldAt((int)Math.Floor(pose.XPx), (int)Math.Floor(pose.YPx))?.Field.Name ?? "By the road";

    /// <summary>With a single implement there is nothing to choose, unless it is off.</summary>
    private static IReadOnlyList<ImplementSwitch> Switches(Vehicle vehicle, int place)
    {
        if (vehicle.Steps[place] is not WorkField work) return [];
        var switches = vehicle.MountedBefore(place).Items.Where(i => i.Implement.Work is not null).Select(i => new ImplementSwitch(i.Implement.Id, i.Implement.Name, !work.SwitchedOff.Contains(i.Implement.Id))).ToList();
        return switches.Count > 1 || switches.Any(s => !s.IsOn) ? switches : [];
    }

    private void Move(StepId step, int places) => Give(vehicle =>
    {
        var place = 0;
        while (place < vehicle.Steps.Count && vehicle.Steps[place].Id != step) place++;
        return new MoveStep(vehicle.Id, step, Math.Clamp(place + places, Math.Min(vehicle.DirectCount, vehicle.Steps.Count - 1), Math.Max(0, vehicle.Steps.Count - 1)));
    });

    /// <summary>Every implement that can go on the vehicle there, with the vehicle that has it now. One that can go in several places is listed for each.</summary>
    private IEnumerable<HudMenuItem> ToAttach()
    {
        if (_planning.Vehicle is not { } vehicle) yield break;
        var mounted = MountedThere(vehicle);
        foreach (var implement in _simulation.Implements.Select(i => i.Implement))
        {
            if (mounted.Has(implement.Id)) continue;
            var places = mounted.PlacesFor(implement).ToList();
            foreach (var place in places)
            {
                var text = places.Count == 1 ? implement.Name : $"{implement.Name}: {HudText.Name(place, _simulation)}";
                if (_simulation.HolderOf(implement.Id) is { } holder) text += $" ({holder.Name})";
                yield return new HudMenuItem(text, () => Add(v => new AddAttachImplement(v.Id, implement.Id, place)));
            }
        }
    }

    private IEnumerable<HudMenuItem> ToDetach() =>
        _planning.Vehicle is { } vehicle ? MountedThere(vehicle).Items.Select(i => new HudMenuItem(i.Implement.Name, () => Add(v => new AddDetachImplement(v.Id, i.Implement.Id)))) : [];

    private IEnumerable<HudMenuItem> ToWaitFor()
    {
        yield return new HudMenuItem("Until a time", () =>
        {
            _waitUntil.Open();
            Refresh();
        });
        if (_planning.Vehicle is { } vehicle && HasTrailer(vehicle)) yield return new HudMenuItem("Until the trailer is full or the harvest done", () => Add(v => new AddWaitForTrailer(v.Id)));
    }

    private bool HasTrailer(Vehicle vehicle) => MountedThere(vehicle).Items.Any(i => i.Implement.Tank is not null);

    private void Give(Func<Vehicle, Command> command)
    {
        if (_planning.Vehicle is { } vehicle) _orders.Give(command(vehicle));
    }

    private void Add(Func<Vehicle, StepCommand> command) => Give(vehicle => command(vehicle) with { At = PlaceToAdd(vehicle) });

    private static Button NewButton(string text, Action pressed)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }
}
