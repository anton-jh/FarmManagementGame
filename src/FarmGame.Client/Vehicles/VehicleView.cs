using FarmGame.Client.Terrain;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Vehicles;

/// <summary>Draws every vehicle and implement where the simulation says it is now, at their true size. What is in a farmyard isn't drawn.</summary>
public sealed partial class VehicleView : Node3D
{
    /// <summary>A click this close to the middle of something small still selects it.</summary>
    private const float MinClickPx = 12;
    private const float BoxMarginMetres = 0.6f;

    private readonly FarmSimulation _simulation;
    private readonly MapSurface _surface;
    private readonly List<MeshInstance3D> _vehicles = [];
    private readonly List<MeshInstance3D> _implements = [];
    private readonly List<VehicleLamps> _lamps = [];

    public VehicleView(FarmSimulation simulation, MapSurface surface)
    {
        _simulation = simulation;
        _surface = surface;
        Models = new MachineModels(simulation);
        AddNew();
    }

    public MachineModels Models { get; }

    /// <summary>Places everything for the simulation's current time, and turns its lamps on or off.</summary>
    /// <param name="lampLight">How strongly lamps show at this time of day.</param>
    /// <param name="speed">Simulated seconds per real second while the game runs.</param>
    /// <param name="isSkipping">Whether the game skips to a time.</param>
    public void Update(float lampLight, int speed, bool isSkipping)
    {
        AddNew();
        for (var i = 0; i < _vehicles.Count; i++)
        {
            var vehicle = _simulation.Vehicles[i];
            _vehicles[i].Visible = OnMap(vehicle) is not null;
            if (!_vehicles[i].Visible) continue;
            _vehicles[i].Transform = Place(vehicle.PoseAt(_simulation.NowMs));
            _lamps[i].Update(_vehicles[i], _simulation.NowMs, lampLight, speed, isSkipping);
        }
        for (var i = 0; i < _implements.Count; i++)
        {
            var implement = _simulation.Implements[i];
            var onMap = OnMap(implement);
            _implements[i].Visible = onMap is not null;
            if (onMap is null) continue;
            VehicleLamps.Set(_implements[i], onMap is Vehicle by ? _lamps[by.Id.Value - 1].Strength : 0);
            var place = Place(PoseOf(onMap));
            _implements[i].Transform = onMap is Vehicle holder ? place.TranslatedLocal(new Vector3(0, 0, MachineModels.BehindMetres(holder.Mounted, implement.Implement.Id))) : place;
        }
    }

    /// <summary>Makes a node for everything that has come to the farm.</summary>
    private void AddNew()
    {
        while (_vehicles.Count < _simulation.Vehicles.Count)
        {
            var vehicle = _simulation.Vehicles[_vehicles.Count];
            Add(_vehicles, Models.Of(vehicle.Type));
            _lamps.Add(new VehicleLamps(vehicle, _vehicles[^1]));
        }
        while (_implements.Count < _simulation.Implements.Count) Add(_implements, Models.Of(_simulation.Implements[_implements.Count].Implement.Type));

        void Add(List<MeshInstance3D> nodes, ArrayMesh model)
        {
            var node = new MeshInstance3D { Mesh = model };
            nodes.Add(node);
            AddChild(node);
        }
    }

    /// <summary>What a vehicle or implement is part of on the map now: an attached implement is part of its vehicle, and anything else is by itself. Null for what is in a farmyard.</summary>
    public object? OnMap(object vehicleOrImplement) => vehicleOrImplement switch
    {
        Vehicle vehicle => vehicle.ParkedIn is null ? vehicle : null,
        FarmImplement implement when _simulation.HolderOf(implement.Implement.Id) is { } holder => OnMap(holder),
        FarmImplement implement => implement.LeftAt is null ? null : implement,
        _ => throw NotAMachine(vehicleOrImplement),
    };

    /// <summary>The <see cref="Vehicle"/> or standing <see cref="FarmImplement"/> under a screen position, if any. An attached implement counts as its vehicle.</summary>
    public object? At(Camera3D camera, Vector2 screen)
    {
        Vector3 from = camera.ProjectRayOrigin(screen), to = from + camera.ProjectRayNormal(screen) * camera.Far;
        object? nearest = null;
        var nearestPx = float.PositiveInfinity;
        var nearestIsUnder = false;
        for (var i = 0; i < _vehicles.Count; i++) Consider(_vehicles[i], _simulation.Vehicles[i]);
        for (var i = 0; i < _implements.Count; i++) Consider(_implements[i], _simulation.Implements[i]);
        return nearest;

        // What is right under the position comes before what is only close to it.
        void Consider(MeshInstance3D node, object machine)
        {
            if (!node.Visible || OnMap(machine) is not { } subject) return;
            var box = node.GetAabb();
            var distancePx = camera.UnprojectPosition(node.Transform * box.GetCenter()).DistanceTo(screen);
            var toNode = node.Transform.AffineInverse();
            var isUnder = box.IntersectsSegment(toNode * from, toNode * to);
            if (!isUnder && (nearestIsUnder || distancePx > MinClickPx)) return;
            if (isUnder == nearestIsUnder && distancePx >= nearestPx) return;
            (nearest, nearestPx, nearestIsUnder) = (subject, distancePx, isUnder);
        }
    }

    /// <summary>The corners, in map pixels, of a box on the ground around a vehicle with everything attached to it, or around an implement that stands on a field. It has to be what <see cref="OnMap"/> gives.</summary>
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

    /// <summary>The ground under the middle of a vehicle or an implement that stands by itself, or where a <see cref="FarmyardArea"/> is. For what is in a farmyard, that is where the farmyard is.</summary>
    public Vector3 MiddleOf(object subject)
    {
        var farmyard = subject switch
        {
            Vehicle vehicle => vehicle.ParkedIn,
            FarmImplement implement => _simulation.FarmyardOf(implement),
            _ => subject as FarmyardArea,
        };
        if (farmyard is not null) return _surface.At(farmyard.Position.X, farmyard.Position.Y);
        var middle = MiddlePx(subject, ShapeOf(subject));
        return _surface.At(middle.X, middle.Y);
    }

    /// <summary>How long a vehicle with everything attached to it is, or an implement that stands by itself, or how wide if that is more.</summary>
    public float LengthOf(object vehicleOrImplement) => ShapeOf(vehicleOrImplement).GetLongestAxisSize();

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
        FarmImplement { LeftAt: { } spot } => spot.Pose,
        _ => throw NotAMachine(vehicleOrImplement),
    };

    private Aabb ShapeOf(object vehicleOrImplement) => vehicleOrImplement switch
    {
        Vehicle vehicle => Models.ShapeOf(vehicle, vehicle.Mounted),
        FarmImplement implement => Models.Of(implement.Implement.Type).GetAabb(),
        _ => throw NotAMachine(vehicleOrImplement),
    };

    private static ArgumentException NotAMachine(object subject) => new($"{subject} is neither a vehicle nor an implement.", nameof(subject));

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
