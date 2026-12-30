using FarmGame.Client.Orders;
using FarmGame.Client.Vehicles;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// The planning view's side: how the selected vehicle is after the selected step, its queue, and what can be added
/// there. Without a selected step, that is the end of its queue.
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
    /// <summary>All there is about the selected vehicle.</summary>
    private readonly VBoxContainer _content = new();

    private readonly Label _none = new() { Text = "No vehicle selected", ThemeTypeVariation = HudTheme.Muted };
    private readonly Label _title = new() { ThemeTypeVariation = HudTheme.Title };
    private readonly Label _when = new() { ThemeTypeVariation = HudTheme.Muted, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
    private readonly InfoRows _state = new();
    private readonly QueueRows<StepId> _queue;
    private readonly Label _empty = new() { Text = "Nothing", ThemeTypeVariation = HudTheme.Muted };
    private readonly Label _addHeading = new() { ThemeTypeVariation = HudTheme.Heading, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
    private readonly Button _addEmpty;
    private readonly Button _addWait;
    private double _untilRefresh;

    public PlanPanel(FarmSimulation simulation, PlayerOrders orders, Planning planning, MachineModels models, FieldLayer fields)
    {
        (_simulation, _orders, _planning, _fields) = (simulation, orders, planning, fields);
        CustomMinimumSize = new Vector2(WidthPx, 0);
        var either = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        either.AddChild(_none);
        either.AddChild(_content);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, VerticalScrollMode = ScrollContainer.ScrollMode.Reserve };
        scroll.AddChild(either);
        AddChild(scroll);

        _picture = new MachinePreview(models, PictureSizePx);
        _queue = new QueueRows<StepId>(Move, step => Give(v => new RemoveStep(v.Id, step)), (step, implement) => Give(v => new SwitchImplement(v.Id, step, implement.Id, implement.IsOn)));
        var buttons = new HFlowContainer();
        buttons.AddChild(HudMenu.Create("Attach", "", ToAttach));
        buttons.AddChild(HudMenu.Create("Detach", "In the farmyard", ToDetach));
        buttons.AddChild(NewButton("Drive to farmyard", () => Add(v => new AddDriveToFarmyard(v.Id))));
        buttons.AddChild(_addEmpty = NewButton("Empty at farmyard", () => Add(v => new AddEmptyAtFarmyard(v.Id))));
        buttons.AddChild(_addWait = NewButton("Wait for full trailer", () => Add(v => new AddWaitForTrailer(v.Id))));
        _addWait.TooltipText = "Until the trailer is full or the harvest done";
        foreach (var part in (ReadOnlySpan<Control>)
                 [
                     _title, _when, _picture, _state, new Label { Text = "Queue", ThemeTypeVariation = HudTheme.Heading }, _queue.Control, _empty, _addHeading, buttons,
                     new Label { Text = "Drag fields and implements into a row", ThemeTypeVariation = HudTheme.Muted },
                 ])
            _content.AddChild(part);

        planning.Changed += Refresh;
        orders.Given += _ => Refresh();
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || (_untilRefresh -= delta) > 0) return;
        Refresh();
    }

    /// <summary>The place in the queue of the selected step, or null for its end.</summary>
    private int? SelectedPlace(Vehicle vehicle)
    {
        for (var i = 0; i < vehicle.Steps.Count; i++)
            if (vehicle.Steps[i].Id == _planning.Step) return i;
        return null;
    }

    /// <summary>Right behind the selected step.</summary>
    private PlanSpot SpotToAdd(Vehicle vehicle) => PlanSpot.After(vehicle, _planning.Step);

    private void Refresh()
    {
        _untilRefresh = RefreshSeconds;
        if (!_planning.IsOpen) return;
        (_none.Visible, _content.Visible) = (_planning.Vehicle is null, _planning.Vehicle is not null);
        if (_planning.Vehicle is not { } vehicle) return;
        _title.Text = vehicle.Name;
        ShowState(vehicle);

        var selected = SelectedPlace(vehicle);
        _empty.Visible = vehicle.Steps.Count == 0;
        _queue.Show(vehicle.Steps.Count, i =>
        {
            var step = vehicle.Steps[i];
            var (time, isAlert) = HudText.StepTime(step, vehicle, _orders, _simulation);
            return new QueueRow<StepId>(step.Id, HudText.Name(vehicle, i, _simulation), time, isAlert, i > 0, i < vehicle.Steps.Count - 1, Switches(vehicle, i));
        });

        _addHeading.Text = selected is { } place ? $"Add after {HudText.Name(vehicle.Steps[place], _simulation)}" : "Add at the end";
        var spot = SpotToAdd(vehicle);
        (_addEmpty.Visible, _addWait.Visible) = (spot.CanCarryGrain, _simulation.ProblemWith(new AddWaitForTrailer(vehicle.Id) { At = spot.Place }) is null);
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
            var name = selected is null ? "its queue" : HudText.Name(selected, _simulation);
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
        return new MoveStep(vehicle.Id, step, Math.Clamp(place + places, 0, Math.Max(0, vehicle.Steps.Count - 1)));
    });

    /// <summary>Every implement that can go on the vehicle there, with the vehicle that has it now. One that can go in several places is listed for each.</summary>
    private IEnumerable<HudMenuItem> ToAttach()
    {
        if (_planning.Vehicle is not { } vehicle) yield break;
        var mounted = SpotToAdd(vehicle).Mounted;
        foreach (var implement in MachineOrder.Implements(_simulation).Select(i => i.Implement))
        {
            if (mounted.Has(implement.Id)) continue;
            var places = mounted.PlacesFor(implement).ToList();
            foreach (var place in places)
            {
                var text = places.Count == 1 ? implement.Name : $"{implement.Name}: {HudText.Name(place, _simulation)}";
                if (_simulation.HolderOf(implement.Id) is { } holder) text += $" ({holder.Name})";
                yield return new HudMenuItem(text, () => Add(v => new AddAttachImplement(v.Id, implement.Id, place)), OrderTiming.Planned);
            }
        }
    }

    private IEnumerable<HudMenuItem> ToDetach() =>
        _planning.Vehicle is { } vehicle ? SpotToAdd(vehicle).Mounted.Items.Select(i => new HudMenuItem(i.Implement.Name, () => Add(v => new AddDetachImplement(v.Id, i.Implement.Id)), OrderTiming.Planned)) : [];

    private void Give(Func<Vehicle, Command> command)
    {
        if (_planning.Vehicle is { } vehicle) _orders.Give(command(vehicle));
    }

    private void Add(Func<Vehicle, StepCommand> command) => Give(vehicle => command(vehicle) with { At = SpotToAdd(vehicle).Place });

    private static Button NewButton(string text, Action pressed)
    {
        var button = new Button { Text = text, FocusMode = FocusModeEnum.None };
        button.Pressed += pressed;
        return button;
    }
}
