using FarmGame.Client.Terrain;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Vehicles;

/// <summary>Draws every vehicle where the simulation says it is now. Vehicles grow as the camera moves away so they stay readable.</summary>
public sealed partial class VehicleView : Node3D
{
    private const float MaxScale = 10;

    /// <summary>A vehicle is kept at least this share of the view's height long, up to <see cref="MaxScale"/>.</summary>
    private const float MinShareOfView = 0.08f;

    private const float MinClickPx = 12;

    private readonly FarmSimulation _simulation;
    private readonly MapSurface _surface;
    private readonly MeshInstance3D[] _vehicles;

    public VehicleView(FarmSimulation simulation, MapSurface surface)
    {
        _simulation = simulation;
        _surface = surface;
        var models = simulation.Vehicles.Select(m => m.Implement).Distinct().ToDictionary(i => i, VehicleModels.Create);
        _vehicles = simulation.Vehicles.Select(m => new MeshInstance3D { Mesh = models[m.Implement] }).ToArray();
        foreach (var vehicle in _vehicles) AddChild(vehicle);
    }

    /// <summary>Places every vehicle for the simulation's current time.</summary>
    /// <param name="viewHeightMetres">How much ground the view shows from top to bottom, seen straight on.</param>
    public void Show(float viewHeightMetres)
    {
        var scale = Mathf.Clamp(viewHeightMetres * MinShareOfView / VehicleModels.LengthMetres, 1, MaxScale);
        for (var i = 0; i < _vehicles.Length; i++) _vehicles[i].Transform = Place(_simulation.Vehicles[i].PoseAt(_simulation.NowMs), scale);
    }

    /// <summary>The vehicle under a screen position, if any; the nearest when several are.</summary>
    public Vehicle? At(Camera3D camera, Vector2 screen)
    {
        Vehicle? nearest = null;
        var nearestPx = float.PositiveInfinity;
        for (var i = 0; i < _vehicles.Length; i++)
        {
            var at = _vehicles[i].Position;
            var centre = camera.UnprojectPosition(at);
            var distance = centre.DistanceTo(screen);
            if (distance > Math.Max(ReachPx(camera, i), MinClickPx) || distance >= nearestPx) continue;
            nearestPx = distance;
            nearest = _simulation.Vehicles[i];
        }
        return nearest;
    }

    /// <summary>Half the vehicle's length across the view, in screen pixels as it is drawn now.</summary>
    public float ReachPx(Camera3D camera, int vehicle)
    {
        var at = _vehicles[vehicle].Position;
        return camera.UnprojectPosition(at).DistanceTo(camera.UnprojectPosition(at + camera.Basis.X * _vehicles[vehicle].Scale.X * VehicleModels.LengthMetres / 2));
    }

    public Vector3 PositionOf(int vehicle)
    {
        var pose = _simulation.Vehicles[vehicle].PoseAt(_simulation.NowMs);
        return _surface.At(pose.XPx, pose.YPx);
    }

    /// <summary>Stands on the ground, tilted to its slope.</summary>
    private Transform3D Place(VehiclePose pose, float scale)
    {
        var at = _surface.At(pose.XPx, pose.YPx);
        var forward = new Vector3((float)pose.DirectionX, 0, (float)pose.DirectionY);
        var right = forward.Cross(Vector3.Up);
        var reach = VehicleModels.LengthMetres * scale / 2;
        var along = forward * 2 * reach + Vector3.Up * (Height(at + forward * reach) - Height(at - forward * reach));
        var across = right * 2 * reach + Vector3.Up * (Height(at + right * reach) - Height(at - right * reach));
        var up = across.Cross(along).Normalized();
        return new Transform3D(Basis.LookingAt(along, up).Scaled(Vector3.One * scale), at);
    }

    private float Height(Vector3 at) => _surface.HeightAt(at.X, at.Z);
}
