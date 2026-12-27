using FarmGame.Client.Orders;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>What a vehicle is doing, and its queue, which the player changes here.</summary>
public sealed partial class VehicleWindow(Vehicle vehicle, FarmSimulation simulation, PlayerOrders orders, FieldPicking picking) : InfoWindow(vehicle.Name)
{
    private readonly List<FieldPixels> _fields = [];
    private InfoRows _now = null!;
    private QueueRows _queue = null!;
    private Label _empty = null!;
    private Button _addFields = null!;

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
        var facts = AddSection();
        facts.Begin();
        facts.Add("Implement", vehicle.Implement.Name);
        facts.Add("Working width", $"{vehicle.Implement.WorkingWidthMetres:0.#} m");
        facts.End();
        _now = AddSection("Now");

        AddHeading("Queue");
        _queue = new QueueRows(Move, step => orders.Give(new RemoveStep(vehicle.Id, step)));
        AddContent(_queue);
        AddContent(_empty = new Label { Text = "Nothing", ThemeTypeVariation = HudTheme.Muted });

        var buttons = new HBoxContainer();
        _addFields = new Button { Text = "Add fields", ToggleMode = true, FocusMode = FocusModeEnum.None };
        _addFields.Pressed += () =>
        {
            if (picking.Vehicle == vehicle) picking.Stop();
            else picking.Start(vehicle);
        };
        buttons.AddChild(_addFields);
        var toFarmyard = new Button { Text = "Add drive to farmyard", FocusMode = FocusModeEnum.None };
        toFarmyard.Pressed += () => orders.Give(new AddDriveToFarmyard(vehicle.Id));
        buttons.AddChild(toFarmyard);
        AddContent(buttons);

        orders.Given += RefreshAfterCommand;
        picking.Changed += ShowPicking;
        ShowPicking();
    }

    protected override void ShowNow()
    {
        var nowMs = simulation.NowMs;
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

    private void ShowPicking() => _addFields.SetPressedNoSignal(picking.Vehicle == vehicle);
}
