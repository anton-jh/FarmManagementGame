using FarmGame.Client.Camera;
using FarmGame.Client.Crops;
using FarmGame.Client.Dev;
using FarmGame.Client.Hud;
using FarmGame.Client.Marks;
using FarmGame.Client.Menus;
using FarmGame.Client.Orders;
using FarmGame.Client.Overlays;
using FarmGame.Client.Saves;
using FarmGame.Client.Scenery;
using FarmGame.Client.Style;
using FarmGame.Client.Terrain;
using FarmGame.Client.Time;
using FarmGame.Client.Vehicles;
using FarmGame.Core.Maps;
using FarmGame.Core.Saves;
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
    private readonly DirectionalLight3D _sun;
    private readonly DevRun? _devRun;

    /// <summary>The vehicle the camera went to last.</summary>
    private Vehicle? _vehicle;

    public FarmView(LoadedFarm loaded, SaveLibrary saves, DevOptions options)
    {
        // The menu stops the game by pausing the scene.
        ProcessMode = ProcessModeEnum.Pausable;
        var (map, heights, simulation) = loaded.Farm;
        var surface = new MapSurface(simulation.World, heights);
        var heightScale = new HeightScale(heights);
        _simulation = simulation;
        _overlay = new OverlayChoice(options.Overlay);
        _clock = new GameClock(simulation);
        var save = loaded.Source as SavedFarm;
        // The player gets time to look around in a farm from another day.
        if (options.Speed is { } speed) _clock.Speed = speed;
        else if (save is not null) _clock.TogglePause();
        _tiles = new GroundTiles(simulation.Ground, map.Fields, loaded.FieldEdges);
        _crops = new CropView(surface, simulation.Ground, _tiles, map.Fields);
        _vehicles = new VehicleView(simulation, surface);
        _marks = new MapMarks(simulation, surface, map.Fields);
        _hoverMark = new HoverMark(surface, _vehicles);
        _camera = new MapCamera(surface);
        var orders = new PlayerOrders(simulation);
        var saver = new FarmSaver(loaded.Farm, saves, save?.Name, isFromSave: save is not null);
        Menu = new GameMenu(simulation, saves, saver);
        _hud = new HudView(simulation, orders, _clock, _overlay, heightScale, _tiles, _camera, _vehicles, surface, map.Fields, loaded.FieldMiddles, Menu.Open, options.Lens, options.Hover);
        _sun = Sun();
        _vehicle = options.Vehicle is { } wanted ? simulation.Vehicles.ElementAtOrDefault(wanted) : null;

        foreach (var node in (ReadOnlySpan<Node>)
                 [Sky(), _sun, new TerrainView(surface, simulation.Ground, _tiles, heightScale), new Backdrop(surface, heightScale), new SceneryView(surface, map), _crops, _vehicles, _marks, _hoverMark, _camera, orders, _hud, saver, Menu])
            AddChild(node);

        var yard = simulation.Farmyards[0].Position;
        var lookAt = options.At is { } at ? surface.At(at.X, at.Y) : _vehicle is not null ? _vehicles.MiddleOf(_vehicle) : surface.At(yard.X, yard.Y);
        _camera.JumpTo(lookAt, (options.ViewHeightMetres ?? StartViewHeightMetres) * _camera.Distance / _camera.ViewHeightMetres);

        if (options.OpenField is { } number && map.Fields.Fields.FirstOrDefault(f => f.Field.Id.Value == number) is { } field) _hud.Windows.Open(field).IsPinned = true;
        if (options.OpenVehicle is { } index && index < simulation.Vehicles.Count)
        {
            _hud.Selection.Select(simulation.Vehicles[index]);
            _hud.Windows.Open(simulation.Vehicles[index]).IsPinned = true;
        }
        if (options.OpenFarmyard is { } yardNumber && simulation.Farmyards.FirstOrDefault(y => y.Farmyard.Id.Value == yardNumber) is { } farmyard) _hud.Windows.Open(farmyard).IsPinned = true;

        if (options.QuitsByItself) AddChild(_devRun = new DevRun(options, _clock, _tiles));
    }

    public GameMenu Menu { get; }

    public override void _Process(double delta)
    {
        _clock.Advance(delta);
        _tiles.Update();
        var lens = _hud.Pointer.Lens;
        _crops.Show(_camera.Distance, _overlay.Shown == Overlay.None || lens.Z > 0);
        _vehicles.Update();
        _hud.Pointer.UpdateHovered();
        _marks.Show(_hud.Windows.FrontPlace as FieldPixels, _hud.Selection.Vehicle, _simulation.NowMs, _camera.ViewHeightMetres, _overlay.Shown != Overlay.None);
        _hoverMark.Show(_hud.Pointer.Hovered, _hud.Pointer.DropTiming, _camera.ViewHeightMetres / _hud.Pointer.Size.Y);
        _hud.ShowLabels(delta);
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
            case Key.F when _simulation.Vehicles.Count > 0:
                var vehicles = MachineOrder.Vehicles(_simulation);
                _vehicle = vehicles[(_vehicle is null ? 0 : vehicles.IndexOf(_vehicle) + 1) % vehicles.Count];
                _camera.GlideTo(_vehicles.MiddleOf(_vehicle));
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
