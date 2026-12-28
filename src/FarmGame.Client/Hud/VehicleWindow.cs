using FarmGame.Client.Orders;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>What a vehicle is doing, and its queue, which the player changes here.</summary>
public sealed partial class VehicleWindow(Vehicle vehicle, FarmSimulation simulation, PlayerOrders orders, FieldPicking picking) : InfoWindow(vehicle.Name)
{
    private readonly List<FieldPixels> _fields = [];
    private InfoRows _implements = null!;
    private InfoRows _now = null!;
    private InfoRows? _grain;
    private QueueRows<StepId> _queue = null!;
    private Label _empty = null!;
    private Button _addFields = null!;
    private TimeChooser _waitUntil = null!;

    public override IReadOnlyList<FieldPixels> ShownFields => _fields;

    public override void _ExitTree()
    {
        orders.Given -= RefreshAfterCommand;
        picking.Changed -= ShowPicking;
        if (picking.Vehicle == vehicle) picking.Stop();
    }

    protected override void Build()
    {
        _implements = AddSection("Implements");
        _now = AddSection("Now");
        if (vehicle.Tank is not null) _grain = AddSection("Grain tank");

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
        if (vehicle.Tank is not null) AddButton(buttons, new Button(), "Empty at farmyard", () => orders.Give(new AddEmptyAtFarmyard(vehicle.Id)));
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

        if (_grain is not null && vehicle.Tank is { CapacityGrams: { } capacityGrams } tank)
        {
            _grain.Begin();
            _grain.Add("Mass", $"{HudText.Tonnes(tank.Grams)} of {HudText.Tonnes(capacityGrams)}");
            _grain.Add("Volume", HudText.CubicMetres(simulation.Grain.Litres(tank.Grams)));
            _grain.End();
        }

        _waitUntil.Refresh();

        _fields.Clear();
        foreach (var step in vehicle.Steps)
            if (step is WorkField work && simulation.Field(work.Field)!.Pixels is var field && !_fields.Contains(field)) _fields.Add(field);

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
        var switches = vehicle.MountedBefore(place).Items.Select(i => new ImplementSwitch(i.Implement.Id, i.Implement.Name, !work.SwitchedOff.Contains(i.Implement.Id))).ToList();
        return switches.Count > 1 || switches.Any(s => !s.IsOn) ? switches : [];
    }

    private void Move(StepId step, int places)
    {
        var place = 0;
        while (place < vehicle.Steps.Count && vehicle.Steps[place].Id != step) place++;
        orders.Give(new MoveStep(vehicle.Id, step, Math.Clamp(place + places, 0, Math.Max(0, vehicle.Steps.Count - 1))));
    }

    private void RefreshAfterCommand(string? refusal) => Refresh();

    private void ShowPicking() => _addFields.SetPressedNoSignal(picking.IsFor(vehicle, PickPurpose.Work));

    private void TogglePicking()
    {
        if (picking.IsFor(vehicle, PickPurpose.Work)) picking.Stop();
        else picking.Start(vehicle, PickPurpose.Work);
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

    private IEnumerable<HudMenuItem> ToDetach() => vehicle.MountedBefore(vehicle.Steps.Count).Items
        .Select(i => new HudMenuItem(i.Implement.Name, () => orders.Give(new AddDetachImplement(vehicle.Id, i.Implement.Id))));

    private IEnumerable<HudMenuItem> ToWaitFor() =>
    [
        new("Until a time", () =>
        {
            _waitUntil.Open();
            Refresh();
        }),
        new("Until a job is done", () => picking.Start(vehicle, PickPurpose.Wait)),
    ];

    private static Button AddButton(Container to, Button button, string text, Action pressed)
    {
        button.Text = text;
        button.FocusMode = FocusModeEnum.None;
        button.Pressed += pressed;
        to.AddChild(button);
        return button;
    }
}
