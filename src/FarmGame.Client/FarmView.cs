using FarmGame.Client.Camera;
using FarmGame.Client.Crops;
using FarmGame.Client.Dev;
using FarmGame.Client.Hud;
using FarmGame.Client.Machines;
using FarmGame.Client.Scenery;
using FarmGame.Client.Style;
using FarmGame.Client.Terrain;
using FarmGame.Client.Time;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client;

/// <summary>A loaded farm: runs its clock and shows its state. Nothing here changes the simulation except by advancing time.</summary>
public sealed partial class FarmView : Node3D
{
    private const float StartViewHeightMetres = 420;

    private static readonly StringName MapLayerParameter = "map_layer";

    private readonly GameClock _clock;
    private readonly GroundTiles _tiles;
    private readonly CropView _crops;
    private readonly MachineView _machines;
    private readonly MapCamera _camera;
    private readonly HudView _hud;
    private readonly DirectionalLight3D _sun;
    private readonly DevRun? _devRun;
    private readonly int _machineCount;
    private int _machine;

    public FarmView(CheckedMap map, HeightField heights, FarmSimulation simulation, DevOptions options)
    {
        var surface = new MapSurface(simulation.World, heights);
        _clock = new GameClock(simulation);
        if (options.Speed is { } speed) _clock.Speed = speed;
        _tiles = new GroundTiles(simulation.Ground, map.Fields);
        _crops = new CropView(surface, simulation.Ground, _tiles, map.Fields);
        _machines = new MachineView(simulation, surface);
        _camera = new MapCamera(surface);
        _hud = new HudView(simulation, _clock, surface) { ShownLayer = options.Layer };
        _sun = Sun();
        _machineCount = simulation.WorkedFields.Count;
        _machine = options.Machine;

        foreach (var node in (ReadOnlySpan<Node>)
                 [Sky(), _sun, new TerrainView(surface, simulation.Ground, _tiles), MapEdge.Create(surface), new SceneryView(surface, map), _crops, _machines, _camera, _hud])
            AddChild(node);

        var lookAt = options.At is { } at ? surface.At(at.X, at.Y) : _machine < _machineCount ? _machines.PositionOf(_machine) : null;
        if (lookAt is { } start)
            _camera.JumpTo(start, (options.ViewHeightMetres ?? StartViewHeightMetres) * _camera.Distance / _camera.ViewHeightMetres);

        if (options.CapturePath is not null || options.BenchmarkSeconds > 0) AddChild(_devRun = new DevRun(options, _clock));
    }

    public override void _Process(double delta)
    {
        _clock.Advance(delta);
        var tilesSent = _tiles.Update();
        _crops.Show(_camera.Distance, _hud.ShownLayer);
        _machines.Show(_camera.ViewHeightMetres);
        RenderingServer.GlobalShaderParameterSet(MapLayerParameter, (int)_hud.ShownLayer);
        _sun.DirectionalShadowMaxDistance = _camera.Distance * 1.5f;
        _devRun?.FrameDone(delta, tilesSent);
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false } key) return;
        switch (key.PhysicalKeycode)
        {
            case Key.Home:
                _camera.ShowWholeMap();
                break;
            case Key.F when _machineCount > 0:
                _machine = (_machine + 1) % _machineCount;
                if (_machines.PositionOf(_machine) is { } at) _camera.GlideTo(at);
                break;
        }
    }

    private static DirectionalLight3D Sun() => new()
    {
        RotationDegrees = new Vector3(-48, -35, 0),
        LightColor = new Color("fff3df"),
        LightEnergy = 1.15f,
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
            AmbientLightEnergy = 0.55f,
        },
    };
}
