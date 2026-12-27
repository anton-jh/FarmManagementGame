using FarmGame.Client.Orders;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>What a vehicle is doing, and its queue, which the player changes here.</summary>
public sealed partial class VehicleWindow(Vehicle vehicle, FarmSimulation simulation, PlayerOrders orders, FieldPicking picking) : InfoWindow(vehicle.Name)
{
    private readonly List<FieldPixels> _fields = [];
    private InfoRows _implement = null!;
    private InfoRows _now = null!;
    private QueueRows _queue = null!;
    private Label _empty = null!;
    private readonly List<(ImplementKind Kind, Button Button)> _addWork = [];

    public override IReadOnlyList<FieldPixels> ShownFields => _fields;

    public override Vehicle? ShownVehicle => vehicle;

    public override void _ExitTree()
    {
        orders.Given -= RefreshAfterCommand;
        picking.Changed -= ShowPicking;
        if (picking.Vehicle == vehicle) picking.Stop();
    }

    protected override void Build()
    {
        _implement = AddSection();
        _now = AddSection("Now");

        AddHeading("Queue");
        _queue = new QueueRows(Move, step => orders.Give(new RemoveStep(vehicle.Id, step)));
        AddContent(_queue);
        AddContent(_empty = new Label { Text = "Nothing", ThemeTypeVariation = HudTheme.Muted });

        AddHeading("Add to queue");
        var buttons = new HFlowContainer();
        IEnumerable<ImplementKind> kinds = vehicle.BuiltIn is { } builtIn ? [builtIn.Kind] : simulation.Implements.Select(i => i.Implement.Kind).Distinct().Order();
        foreach (var kind in kinds) _addWork.Add((kind, AddButton(buttons, new Button { ToggleMode = true }, HudText.Name(kind), () => TogglePicking(kind))));
        if (vehicle.BuiltIn is null)
        {
            buttons.AddChild(AttachMenu());
            AddButton(buttons, new Button(), "Detach", () => orders.Give(new AddDetachImplement(vehicle.Id)));
        }
        AddButton(buttons, new Button(), "Drive to farmyard", () => orders.Give(new AddDriveToFarmyard(vehicle.Id)));
        AddContent(buttons);

        orders.Given += RefreshAfterCommand;
        picking.Changed += ShowPicking;
        ShowPicking();
    }

    protected override void ShowNow()
    {
        var nowMs = simulation.NowMs;
        _implement.Begin();
        _implement.Add("Implement", vehicle.Implement?.Name ?? "None");
        if (vehicle.Implement is { } attached) _implement.Add("Working width", HudText.Metres(attached.WorkingWidthMetres));
        _implement.End();

        _now.Begin();
        _now.Add(HudText.Doing(vehicle, simulation), vehicle.Activity is Working { Job: var job } ? HudText.Percent(job.WorkedShareAt(nowMs)) : "");
        if (HudText.EndMs(vehicle.Activity) is { } endMs)
            _now.Add(vehicle.Activity is Working ? "Done" : "Arrives", HudText.When(simulation.DateAt(endMs), simulation.DateAt(nowMs)));
        _now.End();

        _fields.Clear();
        foreach (var step in vehicle.Steps)
            if (step is WorkField work && simulation.Field(work.Field)!.Pixels is var field && !_fields.Contains(field)) _fields.Add(field);

        _empty.Visible = vehicle.Steps.Count == 0;
        _queue.Show(vehicle.Steps, step =>
        {
            var (time, isAlert) = HudText.StepTime(step, vehicle, orders, simulation);
            return (HudText.Name(step, simulation), time, isAlert);
        });
    }

    private void Move(StepId step, int places)
    {
        var place = 0;
        while (place < vehicle.Steps.Count && vehicle.Steps[place].Id != step) place++;
        orders.Give(new MoveStep(vehicle.Id, step, Math.Clamp(place + places, 0, Math.Max(0, vehicle.Steps.Count - 1))));
    }

    private void RefreshAfterCommand(string? refusal) => Refresh();

    private void ShowPicking()
    {
        foreach (var (kind, button) in _addWork) button.SetPressedNoSignal(IsPicking(kind));
    }

    private bool IsPicking(ImplementKind kind) => picking.Vehicle == vehicle && picking.Kind == kind;

    private void TogglePicking(ImplementKind kind)
    {
        if (IsPicking(kind)) picking.Stop();
        else picking.Start(vehicle, kind);
    }

    /// <summary>Lists the farm's implements, each with the vehicle that has it.</summary>
    private MenuButton AttachMenu()
    {
        var menu = new MenuButton { Text = "Attach", Flat = false, FocusMode = FocusModeEnum.None };
        var popup = menu.GetPopup();
        menu.AboutToPopup += () =>
        {
            popup.Clear();
            foreach (var implement in simulation.Implements)
                popup.AddItem(simulation.HolderOf(implement.Implement.Id) is { } holder ? $"{implement.Implement.Name} ({holder.Name})" : implement.Implement.Name);
        };
        popup.IndexPressed += index => orders.Give(new AddAttachImplement(vehicle.Id, simulation.Implements[(int)index].Implement.Id));
        return menu;
    }

    private static Button AddButton(Container to, Button button, string text, Action pressed)
    {
        button.Text = text;
        button.FocusMode = FocusModeEnum.None;
        button.Pressed += pressed;
        to.AddChild(button);
        return button;
    }
}
