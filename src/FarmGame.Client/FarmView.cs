using FarmGame.Client.Camera;
using FarmGame.Client.Crops;
using FarmGame.Client.Dev;
using FarmGame.Client.Hud;
using FarmGame.Client.Vehicles;
using FarmGame.Client.Marks;
using FarmGame.Client.Orders;
using FarmGame.Client.Overlays;
using FarmGame.Client.Scenery;
using FarmGame.Client.Style;
using FarmGame.Client.Terrain;
using FarmGame.Client.Time;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client;

/// <summary>A loaded farm: runs its clock and shows its state. Only the clock advances the simulation, and only the player's orders change it.</summary>
public sealed partial class FarmView : Node3D
{
    private const float StartViewHeightMetres = 420;

    private static readonly StringName OverlayParameter = "overlay";
    private static readonly StringName LensParameter = "lens";

    private readonly FarmSimulation _simulation;
    private readonly GameClock _clock;
    private readonly OverlayChoice _overlay;
    private readonly GroundTiles _tiles;
    private readonly CropView _crops;
    private readonly VehicleView _vehicles;
    private readonly MapMarks _marks;
    private readonly HoverMark _hoverMark;
    private readonly MapCamera _camera;
    private readonly HudView _hud;
    private readonly PlayerOrders _orders;
    private readonly DirectionalLight3D _sun;
    private readonly DevRun? _devRun;
    private readonly int _vehicleCount;
    private int _vehicle;

    public FarmView(CheckedMap map, HeightField heights, byte[] fieldEdges, IReadOnlyList<PixelPoint> fieldMiddles, FarmSimulation simulation, DevOptions options)
    {
        var surface = new MapSurface(simulation.World, heights);
        var heightScale = new HeightScale(heights);
        _simulation = simulation;
        _overlay = new OverlayChoice(options.Overlay);
        _clock = new GameClock(simulation);
        if (options.Speed is { } speed) _clock.Speed = speed;
        _tiles = new GroundTiles(simulation.Ground, map.Fields, fieldEdges);
        _crops = new CropView(surface, simulation.Ground, _tiles, map.Fields);
        _vehicles = new VehicleView(simulation, surface);
        _marks = new MapMarks(surface, map.Fields);
        _hoverMark = new HoverMark(surface, _vehicles);
        _camera = new MapCamera(surface);
        _orders = new PlayerOrders(simulation);
        _hud = new HudView(simulation, _orders, _clock, _overlay, heightScale, _tiles, _camera, _vehicles, surface, map.Fields, fieldMiddles, options.Lens, options.Hover);
        _sun = Sun();
        _vehicleCount = simulation.Vehicles.Count;
        _vehicle = options.Vehicle;

        foreach (var node in (ReadOnlySpan<Node>)
                 [Sky(), _sun, new TerrainView(surface, simulation.Ground, _tiles, heightScale), new Backdrop(surface, heightScale), new SceneryView(surface, map), _crops, _vehicles, _marks, _hoverMark, _camera, _orders, _hud])
            AddChild(node);

        Vector3? lookAt = options.At is { } at ? surface.At(at.X, at.Y) : _vehicle < _vehicleCount ? _vehicles.MiddleOf(simulation.Vehicles[_vehicle]) : null;
        if (lookAt is { } start)
            _camera.JumpTo(start, (options.ViewHeightMetres ?? StartViewHeightMetres) * _camera.Distance / _camera.ViewHeightMetres);

        if (options.OpenField is { } number && map.Fields.Fields.FirstOrDefault(f => f.Field.Id.Value == number) is { } field) _hud.Windows.Open(field).IsPinned = true;
        if (options.OpenVehicle is { } index && index < _vehicleCount) _hud.Windows.Open(simulation.Vehicles[index]).IsPinned = true;

        if (options.OpenFarmyard is { } yardNumber && simulation.Farmyards.FirstOrDefault(y => y.Farmyard.Id.Value == yardNumber) is { } farmyard) _hud.Windows.Open(farmyard).IsPinned = true;

        if (options.CapturePath is not null || options.BenchmarkSeconds > 0) AddChild(_devRun = new DevRun(options, _clock, _tiles));
    }

    public override void _Process(double delta)
    {
        _clock.Advance(delta);
        _tiles.Update();
        var lens = _hud.Pointer.Lens;
        _crops.Show(_camera.Distance, _overlay.Shown == Overlay.None || lens.Z > 0);
        _vehicles.Update();
        _hud.Pointer.UpdateHovered();
        _marks.Show(_hud.Windows.Front?.ShownFields ?? [], _hud.Windows.FrontVehicle, _simulation.NowMs, _camera.ViewHeightMetres, _overlay.Shown != Overlay.None);
        _hoverMark.Show(_hud.Pointer.Hovered, _camera.ViewHeightMetres / _hud.Pointer.Size.Y);
        _hud.ShowLabels();
        RenderingServer.GlobalShaderParameterSet(OverlayParameter, (int)_overlay.Shown);
        RenderingServer.GlobalShaderParameterSet(LensParameter, lens);
        _sun.DirectionalShadowMaxDistance = _camera.Distance * 1.5f;
        _devRun?.FrameDone(delta);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.PhysicalKeycode)
        {
            case Key.M:
                _camera.ShowWholeMap();
                break;
            case Key.Home when _hud.Windows.FrontVehicle is { } selected:
                _orders.Give(new AddDriveToFarmyard(selected.Id) { At = PlayerOrders.DirectPlace });
                break;
            case Key.F when _vehicleCount > 0:
                _vehicle = (_vehicle + 1) % _vehicleCount;
                _camera.GlideTo(_vehicles.MiddleOf(_simulation.Vehicles[_vehicle]));
                break;
        }
    }

    private static DirectionalLight3D Sun() => new()
    {
        RotationDegrees = new Vector3(-48, -35, 0),
        LightColor = new Color("fff0d6"),
        LightEnergy = 1.1f,
        ShadowEnabled = true,
        ShadowOpacity = 0.75f,
        DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal,
    };

    private static WorldEnvironment Sky() => new()
    {
        Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Color,
            BackgroundColor = Palette.Background,
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = new Color("d5e2ee"),
            AmbientLightEnergy = 0.38f,
        },
    };
}
