using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>The timeline, which the planning view makes larger, with the panel for the selected vehicle beside it.</summary>
public sealed partial class PlanView : HBoxContainer
{
    private const float PlanningShareOfHeight = 0.55f;

    private readonly Planning _planning;
    private readonly PlanPanel _panel;

    public PlanView(FarmSimulation simulation, InfoWindows windows, Planning planning, Timeline timeline, PlanPanel panel)
    {
        (_planning, _panel, Timeline) = (planning, panel, timeline);
        AddThemeConstantOverride("separation", 0);
        AddChild(timeline);
        AddChild(panel);
        planning.Changed += () =>
        {
            if (planning.IsOpen && planning.Vehicle is null && (windows.FrontVehicle ?? MachineOrder.Vehicles(simulation).FirstOrDefault()) is { } vehicle) planning.Select(vehicle);
            else Arrange();
        };
    }

    public Timeline Timeline { get; }

    public override void _Ready()
    {
        GetViewport().SizeChanged += Arrange;
        Arrange();
    }

    public override void _ExitTree() => GetViewport().SizeChanged -= Arrange;

    private void Arrange()
    {
        _panel.Visible = _planning.IsOpen;
        if (_planning.IsOpen) Visible = true;
        CustomMinimumSize = new Vector2(0, _planning.IsOpen ? GetViewportRect().Size.Y * PlanningShareOfHeight : 0);
    }
}
