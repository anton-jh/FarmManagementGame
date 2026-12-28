using FarmGame.Client.Terrain;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Vehicles;

/// <summary>Draws every vehicle and implement where the simulation says it is now, at their true size.</summary>
public sealed partial class VehicleView : Node3D
{
    /// <summary>A click this close to the middle of something small still selects it.</summary>
    private const float MinClickPx = 12;
    private const float BoxMarginMetres = 0.6f;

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
    public void Update()
    {
        for (var i = 0; i < _vehicles.Length; i++) _vehicles[i].Transform = Place(_simulation.Vehicles[i].PoseAt(_simulation.NowMs));
        for (var i = 0; i < _implements.Length; i++)
        {
            var implement = _simulation.Implements[i];
            var holder = _simulation.HolderOf(implement.Implement.Id);
            var place = Place(holder?.PoseAt(_simulation.NowMs) ?? implement.Pose);
            _implements[i].Transform = holder is null ? place : place.TranslatedLocal(new Vector3(0, 0, BehindMetres(holder.Mounted, implement.Implement.Id)));
        }
    }

    /// <summary>The <see cref="Vehicle"/> or standing <see cref="FarmImplement"/> under a screen position, if any. An attached implement counts as its vehicle.</summary>
    public object? At(Camera3D camera, Vector2 screen)
    {
        Vector3 from = camera.ProjectRayOrigin(screen), to = from + camera.ProjectRayNormal(screen) * camera.Far;
        object? nearest = null;
        var nearestPx = float.PositiveInfinity;
        var nearestIsUnder = false;
        for (var i = 0; i < _vehicles.Length; i++) Consider(_vehicles[i], _simulation.Vehicles[i]);
        for (var i = 0; i < _implements.Length; i++)
        {
            var implement = _simulation.Implements[i];
            Consider(_implements[i], (object?)_simulation.HolderOf(implement.Implement.Id) ?? implement);
        }
        return nearest;

        // What is right under the position comes before what is only close to it.
        void Consider(MeshInstance3D node, object subject)
        {
            var box = node.GetAabb();
            var distancePx = camera.UnprojectPosition(node.Transform * box.GetCenter()).DistanceTo(screen);
            var toNode = node.Transform.AffineInverse();
            var isUnder = box.IntersectsSegment(toNode * from, toNode * to);
            if (!isUnder && (nearestIsUnder || distancePx > MinClickPx)) return;
            if (isUnder == nearestIsUnder && distancePx >= nearestPx) return;
            (nearest, nearestPx, nearestIsUnder) = (subject, distancePx, isUnder);
        }
    }

    /// <summary>The corners, in map pixels, of a box on the ground around a vehicle with everything attached to it, or around a standing implement.</summary>
    /// <param name="minMetres">The box is at least this long and wide.</param>
    public void BoxAround(object vehicleOrImplement, float minMetres, Span<Vector2> cornersPx)
    {
        var box = ShapeOf(vehicleOrImplement);
        var centre = MiddlePx(vehicleOrImplement, box);
        var across = Math.Max(box.Size.X / 2 + BoxMarginMetres, minMetres / 2);
        var along = Math.Max(box.Size.Z / 2 + BoxMarginMetres, minMetres / 2);
        var back = BackPx(PoseOf(vehicleOrImplement));
        var right = new Vector2(back.Y, -back.X);
        cornersPx[0] = Corner(-across, -along);
        cornersPx[1] = Corner(across, -along);
        cornersPx[2] = Corner(across, along);
        cornersPx[3] = Corner(-across, along);

        Vector2 Corner(float x, float z) => centre + right * x + back * z;
    }

    /// <summary>The ground under the middle of what <see cref="BoxAround"/> goes around.</summary>
    public Vector3 MiddleOf(object vehicleOrImplement)
    {
        var middle = MiddlePx(vehicleOrImplement, ShapeOf(vehicleOrImplement));
        return _surface.At(middle.X, middle.Y);
    }

    /// <summary>The middle of its shape in map pixels. Shapes are as wide to the left as to the right.</summary>
    private Vector2 MiddlePx(object vehicleOrImplement, Aabb shape)
    {
        var pose = PoseOf(vehicleOrImplement);
        return new Vector2((float)pose.XPx, (float)pose.YPx) + BackPx(pose) * shape.GetCenter().Z;
    }

    /// <summary>One metre backwards, in map pixels.</summary>
    private Vector2 BackPx(VehiclePose pose) => -new Vector2((float)pose.DirectionX, (float)pose.DirectionY) / _surface.MetresPerPixel;

    private VehiclePose PoseOf(object vehicleOrImplement) => vehicleOrImplement switch
    {
        Vehicle vehicle => vehicle.PoseAt(_simulation.NowMs),
        FarmImplement implement => implement.Pose,
        _ => throw new ArgumentException("Neither a vehicle nor an implement.", nameof(vehicleOrImplement)),
    };

    /// <summary>The space it takes up, in metres from the working line, with what is attached to it.</summary>
    private Aabb ShapeOf(object vehicleOrImplement)
    {
        var vehicle = vehicleOrImplement as Vehicle;
        Aabb? shape = null;
        for (var i = 0; vehicle is not null && shape is null && i < _vehicles.Length; i++)
            if (_simulation.Vehicles[i] == vehicle) shape = _vehicles[i].GetAabb();
        for (var i = 0; i < _implements.Length; i++)
        {
            var implement = _simulation.Implements[i];
            if (implement == vehicleOrImplement) return _implements[i].GetAabb();
            if (vehicle is null || _simulation.HolderOf(implement.Implement.Id) != vehicle) continue;
            var box = _implements[i].GetAabb();
            box.Position += Vector3.Back * BehindMetres(vehicle.Mounted, implement.Implement.Id);
            shape = shape?.Merge(box) ?? box;
        }
        return shape ?? throw new ArgumentException("Not on this farm.", nameof(vehicleOrImplement));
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

    /// <summary>Stands on the ground, tilted to its slope.</summary>
    private Transform3D Place(VehiclePose pose)
    {
        var at = _surface.At(pose.XPx, pose.YPx);
        var forward = new Vector3((float)pose.DirectionX, 0, (float)pose.DirectionY);
        var right = forward.Cross(Vector3.Up);
        const float reach = VehicleModels.LengthMetres / 2;
        var along = forward * 2 * reach + Vector3.Up * (Height(at + forward * reach) - Height(at - forward * reach));
        var across = right * 2 * reach + Vector3.Up * (Height(at + right * reach) - Height(at - right * reach));
        var up = across.Cross(along).Normalized();
        return new Transform3D(Basis.LookingAt(along, up), at);
    }

    private float Height(Vector3 at) => _surface.HeightAt(at.X, at.Z);
}
