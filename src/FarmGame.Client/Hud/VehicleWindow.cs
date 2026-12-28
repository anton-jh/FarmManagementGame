using FarmGame.Client.Orders;
using FarmGame.Client.Vehicles;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>What a vehicle has attached, what it is doing, and what comes next.</summary>
public sealed partial class VehicleWindow(Vehicle vehicle, FarmSimulation simulation, PlayerOrders orders, Planning planning, MachineModels models, OrderDrag drag) : InfoWindow(vehicle.Name)
{
    private const int MostNext = 4;

    private readonly List<FieldPixels> _fields = [];
    private InfoRows _now = null!;
    private Label _grainHeading = null!;
    private InfoRows _grain = null!;
    private Label _nextHeading = null!;
    private InfoRows _next = null!;

    public override IReadOnlyList<FieldPixels> ShownFields => _fields;

    public override void _ExitTree() => orders.Given -= RefreshAfterCommand;

    protected override void Build()
    {
        AddContent(new AttachedView(vehicle, simulation, orders, models, drag));
        _now = AddSection("Now");
        _grainHeading = AddHeading("Grain");
        _grain = AddSection();
        _nextHeading = AddHeading("Next");
        _next = AddSection();

        var plan = new Button { Text = "Plan", TooltipText = "Change what it does later", FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        plan.Pressed += () =>
        {
            planning.Select(vehicle);
            planning.IsOpen = true;
        };
        AddContent(plan);
        orders.Given += RefreshAfterCommand;
    }

    protected override void ShowNow()
    {
        var nowMs = simulation.NowMs;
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
        _grainHeading.Visible = vehicle.CanCarryGrain;

        ShowNext();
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
    }

    /// <summary>The steps after the one under way.</summary>
    private void ShowNext()
    {
        _nextHeading.Visible = _next.Visible = vehicle.Steps.Count > 1;
        _next.Begin();
        for (var i = 1; i < vehicle.Steps.Count; i++)
        {
            if (i > MostNext)
            {
                _next.Add($"{vehicle.Steps.Count - i} more", "");
                break;
            }
            var (time, isAlert) = HudText.StepTime(vehicle.Steps[i], vehicle, orders, simulation);
            _next.Add(HudText.Name(vehicle, i, simulation), time, isAlert: isAlert, timing: OrderMark.Of(vehicle, i));
        }
        _next.End();
    }

    private void RefreshAfterCommand(string? refusal) => Refresh();
}
