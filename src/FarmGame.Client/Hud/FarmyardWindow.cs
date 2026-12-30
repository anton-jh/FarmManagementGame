using FarmGame.Client.Orders;
using FarmGame.Client.Vehicles;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Hud;

/// <summary>The vehicles parked in a farmyard and the implements kept there. Clicking one selects it, double-clicking it opens its window, and right-clicking a vehicle its menu. The first farmyard, where all new ones come, can add more.</summary>
public sealed partial class FarmyardWindow(FarmyardArea farmyard, FarmSimulation simulation, PlayerOrders orders, MachineModels models, InfoWindows windows, Selection selection, VehicleMenu menu, OrderDrag drag) : InfoWindow(farmyard.Farmyard.Name, WidthPx)
{
    private const float WidthPx = 548;
    private const int Columns = 3;

    private readonly Dictionary<Vehicle, MachineCard> _vehicles = [];
    private readonly Dictionary<FarmImplement, MachineCard> _implements = [];
    private GridContainer _vehicleGrid = null!;
    private GridContainer _implementGrid = null!;
    private Label _noVehicles = null!;
    private Label _noImplements = null!;

    protected override void Build()
    {
        AddHeading("Vehicles");
        AddTypes("Add vehicle", simulation.VehicleTypes, t => t.Name, (picture, type) => picture.Show(type), type => new AddVehicle(type.Id));
        _vehicleGrid = AddMachines(out _noVehicles);
        AddHeading("Implements");
        AddTypes("Add implement", simulation.ImplementTypes, t => t.Name, (picture, type) => picture.Show(type), type => new AddImplement(type.Id));
        _implementGrid = AddMachines(out _noImplements);
        orders.Given += RefreshAfterCommand;
    }

    public override void _ExitTree() => orders.Given -= RefreshAfterCommand;

    private void RefreshAfterCommand(string? refusal) => Refresh();

    protected override void ShowNow()
    {
        AddNew();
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

    /// <summary>Makes a card for everything that has come to the farm, and puts it in its place among the others.</summary>
    private void AddNew()
    {
        var (hasNewVehicle, hasNewImplement) = (simulation.Vehicles.Count > _vehicles.Count, simulation.Implements.Count > _implements.Count);
        foreach (var vehicle in simulation.Vehicles.Skip(_vehicles.Count))
        {
            var card = AddCard(_vehicleGrid, vehicle, vehicle.Name, () => selection.Select(vehicle), spot => windows.Open(vehicle, spot));
            card.RightClicked += at => menu.Open(vehicle, at);
            _vehicles.Add(vehicle, card);
        }
        foreach (var implement in simulation.Implements.Skip(_implements.Count))
        {
            var card = AddCard(_implementGrid, implement, implement.Implement.Name, () => selection.Select(implement), spot => windows.Open(implement, spot));
            card.About = HudText.Name(implement.Implement.Kind);
            card.Picture.Show(implement.Implement);
            _implements.Add(implement, card);
        }
        if (hasNewVehicle) Arrange(_vehicleGrid, MachineOrder.Vehicles(simulation).Select(v => _vehicles[v]));
        if (hasNewImplement) Arrange(_implementGrid, MachineOrder.Implements(simulation).Select(i => _implements[i]));

        static void Arrange(GridContainer grid, IEnumerable<MachineCard> cards)
        {
            var place = 0;
            foreach (var card in cards) grid.MoveChild(card, place++);
        }
    }

    private GridContainer AddMachines(out Label none)
    {
        AddContent(none = new Label { Text = "None", ThemeTypeVariation = HudTheme.Muted });
        return AddGrid();
    }

    /// <summary>A button that unfolds the types to choose from. Choosing one adds a machine and leaves them unfolded for the next. They are above the machines, so that they stay in place meanwhile.</summary>
    private void AddTypes<TType>(string text, IReadOnlyList<TType> types, Func<TType, string> nameOf, Action<MachinePreview, TType> show, Func<TType, Command> toAdd)
    {
        if (farmyard != simulation.Farmyards[0]) return;
        var unfold = new Button { Text = text, ToggleMode = true, FocusMode = FocusModeEnum.None, SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        AddContent(unfold);
        var grid = AddGrid();
        grid.Visible = false;
        unfold.Toggled += isUnfolded => grid.Visible = isUnfolded;
        foreach (var type in types)
        {
            var card = new MachineCard(models, nameOf(type)) { About = "Add" };
            show(card.Picture, type);
            card.Pressed += () => orders.Give(toAdd(type));
            grid.AddChild(card);
        }
    }

    private GridContainer AddGrid()
    {
        var grid = new GridContainer { Columns = Columns };
        foreach (var direction in new[] { "h", "v" }) grid.AddThemeConstantOverride($"{direction}_separation", HudTheme.Gap);
        AddContent(grid);
        return grid;
    }

    private MachineCard AddCard(GridContainer grid, object machine, string name, Action select, Action<Vector2> open)
    {
        var card = new MachineCard(models, name);
        card.Pressed += () =>
        {
            if (drag.WasDragged) return;
            select();
            if (card.IsDoubleClick) open(windows.GetLocalMousePosition());
        };
        card.Grabbed += at => drag.Press(machine, at);
        grid.AddChild(card);
        return card;
    }
}
