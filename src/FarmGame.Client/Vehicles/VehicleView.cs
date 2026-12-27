using FarmGame.Client.Terrain;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Vehicles;

/// <summary>Draws every vehicle and implement where the simulation says it is now. They grow as the camera moves away so they stay readable.</summary>
public sealed partial class VehicleView : Node3D
{
    private const float MaxScale = 10;

    /// <summary>A vehicle is kept at least this share of the view's height long, up to <see cref="MaxScale"/>.</summary>
    private const float MinShareOfView = 0.08f;

    private const float MinClickPx = 12;

    private readonly FarmSimulation _simulation;
    private readonly MapSurface _surface;
    private readonly MeshInstance3D[] _vehicles;
    private readonly MeshInstance3D[] _implements;

    public VehicleView(FarmSimulation simulation, MapSurface surface)
    {
        _simulation = simulation;
        _surface = surface;
        _vehicles = simulation.Vehicles.Select(v => new MeshInstance3D { Mesh = VehicleModels.Create(v) }).ToArray();
        _implements = simulation.Implements.Select(i => new MeshInstance3D { Mesh = VehicleModels.Create(i.Implement) }).ToArray();
        foreach (var node in _vehicles.Concat(_implements)) AddChild(node);
    }

    /// <summary>Places everything for the simulation's current time.</summary>
    /// <param name="viewHeightMetres">How much ground the view shows from top to bottom, seen straight on.</param>
    public void Show(float viewHeightMetres)
    {
        var scale = Mathf.Clamp(viewHeightMetres * MinShareOfView / VehicleModels.LengthMetres, 1, MaxScale);
        for (var i = 0; i < _vehicles.Length; i++) _vehicles[i].Transform = Place(_simulation.Vehicles[i].PoseAt(_simulation.NowMs), scale);
        for (var i = 0; i < _implements.Length; i++)
        {
            var implement = _simulation.Implements[i];
            var holder = _simulation.HolderOf(implement.Implement.Id);
            var place = Place(holder?.PoseAt(_simulation.NowMs) ?? implement.Parking, scale);
            _implements[i].Transform = holder is null ? place : place.TranslatedLocal(new Vector3(0, 0, BehindMetres(holder.Mounted, implement.Implement.Id)));
        }
    }

    /// <summary>The <see cref="Vehicle"/> or parked <see cref="FarmImplement"/> under a screen position, if any; the nearest when several are.</summary>
    public object? At(Camera3D camera, Vector2 screen)
    {
        object? nearest = null;
        var nearestPx = float.PositiveInfinity;
        for (var i = 0; i < _vehicles.Length; i++) Consider(_vehicles[i], _simulation.Vehicles[i]);
        for (var i = 0; i < _implements.Length; i++)
            if (_simulation.HolderOf(_simulation.Implements[i].Implement.Id) is null) Consider(_implements[i], _simulation.Implements[i]);
        return nearest;

        void Consider(MeshInstance3D node, object subject)
        {
            var distance = camera.UnprojectPosition(node.Position).DistanceTo(screen);
            if (distance > Math.Max(ReachPx(camera, node), MinClickPx) || distance >= nearestPx) return;
            nearestPx = distance;
            nearest = subject;
        }
    }

    /// <summary>How far behind the working line an attached implement is.</summary>
    private static float BehindMetres(MountedImplements mounted, ImplementId implement)
    {
        var behind = 0f;
        for (var i = 0; i < mounted.Items.Count; i++)
        {
            var (item, place) = mounted.Items[i];
            var isInFront = place.Point == MountPoint.FrontThreePoint;
            if (item.Id == implement) return isInFront ? -VehicleModels.FrontMetres : behind;
            if (!isInFront) behind += VehicleModels.ImplementSpacingMetres;
        }
        throw new ArgumentException($"'{implement}' isn't attached.", nameof(implement));
    }

    /// <summary>Half the vehicle's length across the view, in screen pixels as it is drawn now.</summary>
    public float ReachPx(Camera3D camera, int vehicle) => ReachPx(camera, _vehicles[vehicle]);

    public Vector3 PositionOf(int vehicle)
    {
        var pose = _simulation.Vehicles[vehicle].PoseAt(_simulation.NowMs);
        return _surface.At(pose.XPx, pose.YPx);
    }

    private static float ReachPx(Camera3D camera, MeshInstance3D node) =>
        camera.UnprojectPosition(node.Position).DistanceTo(camera.UnprojectPosition(node.Position + camera.Basis.X * node.Scale.X * VehicleModels.LengthMetres / 2));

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
