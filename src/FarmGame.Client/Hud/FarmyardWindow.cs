using FarmGame.Client.Vehicles;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>The vehicles parked in a farmyard and the implements kept there. Clicking one opens its window, and right-clicking a vehicle its menu.</summary>
public sealed partial class FarmyardWindow(FarmyardArea farmyard, FarmSimulation simulation, MachineModels models, InfoWindows windows, VehicleMenu menu, MachineDrag drag) : InfoWindow(farmyard.Farmyard.Name, WidthPx)
{
    private const float WidthPx = 548;
    private const int Columns = 3;

    private readonly Dictionary<Vehicle, MachineCard> _vehicles = [];
    private readonly Dictionary<FarmImplement, MachineCard> _implements = [];
    private Label _noVehicles = null!;
    private Label _noImplements = null!;

    public override IReadOnlyList<FieldPixels> ShownFields => [];

    protected override void Build()
    {
        var vehicles = AddGrid("Vehicles", out _noVehicles);
        foreach (var vehicle in simulation.Vehicles)
        {
            var card = AddCard(vehicles, vehicle, vehicle.Name, spot => windows.Open(vehicle, spot));
            card.RightClicked += at => menu.Open(vehicle, at);
            _vehicles.Add(vehicle, card);
        }
        var implements = AddGrid("Implements", out _noImplements);
        foreach (var implement in simulation.Implements)
        {
            var card = AddCard(implements, implement, implement.Implement.Name, spot => windows.Open(implement, spot));
            card.About = HudText.Name(implement.Implement.Kind);
            card.Picture.Show(implement.Implement);
            _implements.Add(implement, card);
        }
    }

    protected override void ShowNow()
    {
        _noVehicles.Visible = _noImplements.Visible = true;
        foreach (var (vehicle, card) in _vehicles)
        {
            card.Visible = vehicle.ParkedIn == farmyard;
            if (!card.Visible) continue;
            _noVehicles.Visible = false;
            card.About = HudText.Doing(vehicle, simulation);
            card.Picture.Show(vehicle);
        }
        foreach (var (implement, card) in _implements)
        {
            card.Visible = simulation.FarmyardOf(implement) == farmyard;
            if (card.Visible) _noImplements.Visible = false;
        }
    }

    public override object? MachineAt(Vector2 screen)
    {
        foreach (var (vehicle, card) in _vehicles)
            if (IsUnder(card)) return vehicle;
        foreach (var (implement, card) in _implements)
            if (IsUnder(card)) return implement;
        return null;

        bool IsUnder(MachineCard card) => card.Visible && card.GetGlobalRect().HasPoint(screen);
    }

    private GridContainer AddGrid(string heading, out Label none)
    {
        AddHeading(heading);
        AddContent(none = new Label { Text = "None", ThemeTypeVariation = HudTheme.Muted });
        var grid = new GridContainer { Columns = Columns };
        foreach (var direction in new[] { "h", "v" }) grid.AddThemeConstantOverride($"{direction}_separation", HudTheme.Gap);
        AddContent(grid);
        return grid;
    }

    private MachineCard AddCard(GridContainer grid, object machine, string name, Action<Vector2> open)
    {
        var card = new MachineCard(models, name);
        card.Pressed += () =>
        {
            if (!drag.WasDragged) open(windows.GetLocalMousePosition());
        };
        card.Grabbed += at => drag.Press(machine, at);
        grid.AddChild(card);
        return card;
    }
}
