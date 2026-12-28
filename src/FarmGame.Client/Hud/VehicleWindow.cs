using FarmGame.Client.Orders;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>What a vehicle is doing, and its queue, which the player changes here.</summary>
public sealed partial class VehicleWindow(Vehicle vehicle, FarmSimulation simulation, PlayerOrders orders, FieldPicking picking) : InfoWindow(vehicle.Name)
{
    private readonly List<FieldPixels> _fields = [];
    private InfoRows _implements = null!;
    private InfoRows _now = null!;
    private Label _grainHeading = null!;
    private InfoRows _grain = null!;
    private QueueRows<StepId> _queue = null!;
    private Label _empty = null!;
    private Button _addFields = null!;
    private Button _addEmpty = null!;
    private Button _addSupport = null!;
    private MenuButton _addLeave = null!;
    private TimeChooser _waitUntil = null!;

    public override IReadOnlyList<FieldPixels> ShownFields => _fields;

    public override void _ExitTree()
    {
        orders.Given -= RefreshAfterCommand;
        picking.Changed -= ShowPicking;
        if (picking.Current?.Vehicle == vehicle) picking.Stop();
    }

    protected override void Build()
    {
        _implements = AddSection("Implements");
        _now = AddSection("Now");
        _grainHeading = AddHeading("Grain");
        _grain = AddSection();

        AddHeading("Queue");
        _queue = new QueueRows<StepId>(Move, step => orders.Give(new RemoveStep(vehicle.Id, step)),
            (step, implement) => orders.Give(new SwitchImplement(vehicle.Id, step, implement.Id, implement.IsOn)));
        AddContent(_queue.Control);
        AddContent(_empty = new Label { Text = "Nothing", ThemeTypeVariation = HudTheme.Muted });

        AddHeading("Add to queue");
        var buttons = new HFlowContainer();
        _addFields = AddButton(buttons, new Button { ToggleMode = true }, "Fields", TogglePicking);
        buttons.AddChild(HudMenu.Create("Attach", "", ToAttach));
        buttons.AddChild(HudMenu.Create("Detach", "", ToDetach));
        AddButton(buttons, new Button(), "Drive to farmyard", () => orders.Give(new AddDriveToFarmyard(vehicle.Id)));
        AddButton(buttons, new Button(), "Drive to spot", () => picking.Start(vehicle, new PickPurpose.Drive()));
        buttons.AddChild(_addLeave = HudMenu.Create("Leave", "", ToLeave));
        _addEmpty = AddButton(buttons, new Button(), "Empty at farmyard", () => orders.Give(new AddEmptyAtFarmyard(vehicle.Id)));
        _addSupport = AddButton(buttons, new Button(), "Support harvest", () => picking.Start(vehicle, new PickPurpose.Support()));
        buttons.AddChild(HudMenu.Create("Wait", "", ToWaitFor));
        AddContent(buttons);
        AddContent(_waitUntil = new TimeChooser(simulation, untilMs => orders.Give(new AddWaitUntil(vehicle.Id, untilMs))));

        orders.Given += RefreshAfterCommand;
        picking.Changed += ShowPicking;
        ShowPicking();
    }

    protected override void ShowNow()
    {
        var nowMs = simulation.NowMs;
        _implements.Begin();
        foreach (var (implement, place) in vehicle.Mounted.Items) _implements.Add(HudText.Name(place, simulation), implement.Name);
        if (vehicle.Mounted.Items.Count == 0) _implements.Add("None", "");
        _implements.End();

        _now.Begin();
        _now.Add(HudText.Doing(vehicle, simulation), vehicle.Activity is Working or Standing && vehicle.Activity.Pass is { } at ? HudText.Percent(at.Job.WorkedShareAt(nowMs)) : "");
        if (vehicle.Activity is Working { Pass: { } pass }) _now.Add("Speed", HudText.KmPerHour(pass.SpeedKmPerHour));
        if (HudText.EndMs(vehicle, orders) is { } endMs)
            _now.Add(vehicle.Activity is Driving ? "Arrives" : "Done", HudText.When(simulation.DateAt(endMs), simulation.DateAt(nowMs)));
        _now.End();

        _grain.Begin();
        if (vehicle.Tank is { } tank) HudText.AddGrain(_grain, "Tank", tank, simulation);
        foreach (var (implement, _) in vehicle.Mounted.Items)
            if (simulation.Implement(implement.Id)!.Load is { } load) HudText.AddGrain(_grain, implement.Name, load, simulation);
        _grain.End();
        _grainHeading.Visible = vehicle.Tank is not null || TrailersOf(vehicle.Mounted).Any();
        _addLeave.Visible = AttachedAfterQueue().Any();
        _addSupport.Visible = TrailersAfterQueue().Any();
        _addEmpty.Visible = vehicle.Tank is not null || TrailersAfterQueue().Any();

        _waitUntil.Refresh();

        _fields.Clear();
        foreach (var step in vehicle.Steps)
        {
            FieldId? id = step switch
            {
                WorkField work => work.Field,
                SupportJob support => support.Field,
                _ => null,
            };
            if (id is { } shown && simulation.Field(shown)!.Pixels is var field && !_fields.Contains(field)) _fields.Add(field);
        }

        _empty.Visible = vehicle.Steps.Count == 0;
        _queue.Show(vehicle.Steps.Count, i =>
        {
            var step = vehicle.Steps[i];
            var (time, isAlert) = HudText.StepTime(step, vehicle, orders, simulation);
            return new QueueRow<StepId>(step.Id, HudText.Name(vehicle, i, simulation), time, isAlert, i > 0, i < vehicle.Steps.Count - 1, Switches(i));
        });
    }

    /// <summary>With a single implement there is nothing to choose, unless it is off.</summary>
    private IReadOnlyList<ImplementSwitch> Switches(int place)
    {
        if (vehicle.Steps[place] is not WorkField work) return [];
        var switches = vehicle.MountedBefore(place).Items.Where(i => i.Implement.Work is not null).Select(i => new ImplementSwitch(i.Implement.Id, i.Implement.Name, !work.SwitchedOff.Contains(i.Implement.Id))).ToList();
        return switches.Count > 1 || switches.Any(s => !s.IsOn) ? switches : [];
    }

    private void Move(StepId step, int places)
    {
        var place = 0;
        while (place < vehicle.Steps.Count && vehicle.Steps[place].Id != step) place++;
        orders.Give(new MoveStep(vehicle.Id, step, Math.Clamp(place + places, 0, Math.Max(0, vehicle.Steps.Count - 1))));
    }

    private void RefreshAfterCommand(string? refusal) => Refresh();

    private void ShowPicking() => _addFields.SetPressedNoSignal(picking.IsFor(vehicle, new PickPurpose.Work()));

    private void TogglePicking()
    {
        if (picking.IsFor(vehicle, new PickPurpose.Work())) picking.Stop();
        else picking.Start(vehicle, new PickPurpose.Work());
    }

    /// <summary>Every implement that can go on the vehicle after its queue, with the vehicle that has it now. One that can go in several places is listed for each.</summary>
    private IEnumerable<HudMenuItem> ToAttach()
    {
        var mounted = vehicle.MountedBefore(vehicle.Steps.Count);
        foreach (var implement in simulation.Implements.Select(i => i.Implement))
        {
            if (mounted.Has(implement.Id)) continue;
            var places = mounted.PlacesFor(implement).ToList();
            foreach (var place in places)
            {
                var text = places.Count == 1 ? implement.Name : $"{implement.Name}: {HudText.Name(place, simulation)}";
                if (simulation.HolderOf(implement.Id) is { } holder) text += $" ({holder.Name})";
                yield return new HudMenuItem(text, () => orders.Give(new AddAttachImplement(vehicle.Id, implement.Id, place)));
            }
        }
    }

    private IEnumerable<HudMenuItem> ToDetach() => AttachedAfterQueue().Select(i => new HudMenuItem(i.Name, () => orders.Give(new AddDetachImplement(vehicle.Id, i.Id))));

    private IEnumerable<HudMenuItem> ToLeave() => AttachedAfterQueue().Select(i => new HudMenuItem(i.Name, () => picking.Start(vehicle, new PickPurpose.Leave(i.Id))));

    private IEnumerable<HudMenuItem> ToWaitFor()
    {
        yield return new HudMenuItem("Until a time", () =>
        {
            _waitUntil.Open();
            Refresh();
        });
        yield return new HudMenuItem("Until a job is done", () => picking.Start(vehicle, new PickPurpose.Wait()));
        if (TrailersAfterQueue().Any()) yield return new HudMenuItem("Until the trailer is full or the harvest done", () => orders.Give(new AddWaitForTrailer(vehicle.Id)));
    }

    private IEnumerable<Implement> AttachedAfterQueue() => vehicle.MountedBefore(vehicle.Steps.Count).Items.Select(i => i.Implement);

    private IEnumerable<Implement> TrailersAfterQueue() => TrailersOf(vehicle.MountedBefore(vehicle.Steps.Count));

    private static IEnumerable<Implement> TrailersOf(MountedImplements mounted) => mounted.Items.Select(i => i.Implement).Where(i => i.Tank is not null);

    private static Button AddButton(Container to, Button button, string text, Action pressed)
    {
        button.Text = text;
        button.FocusMode = FocusModeEnum.None;
        button.Pressed += pressed;
        to.AddChild(button);
        return button;
    }
}
