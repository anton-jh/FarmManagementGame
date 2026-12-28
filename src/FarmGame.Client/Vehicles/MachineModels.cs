using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Vehicles;

/// <summary>The model of every vehicle and implement on the farm, and how they go together.</summary>
public sealed class MachineModels(FarmSimulation simulation)
{
    private readonly Dictionary<VehicleId, ArrayMesh> _vehicles = simulation.Vehicles.ToDictionary(v => v.Id, VehicleModels.Create);
    private readonly Dictionary<ImplementId, ArrayMesh> _implements = simulation.Implements.ToDictionary(i => i.Implement.Id, i => VehicleModels.Create(i.Implement));

    /// <summary>Without what is attached to it.</summary>
    public ArrayMesh Of(Vehicle vehicle) => _vehicles[vehicle.Id];

    public ArrayMesh Of(ImplementId implement) => _implements[implement];

    /// <summary>The space a vehicle takes up with these implements attached, in metres from the working line.</summary>
    public Aabb ShapeOf(Vehicle vehicle, MountedImplements mounted)
    {
        var shape = Of(vehicle).GetAabb();
        for (var i = 0; i < mounted.Items.Count; i++)
        {
            var implement = mounted.Items[i].Implement.Id;
            var box = Of(implement).GetAabb();
            box.Position += Vector3.Back * BehindMetres(mounted, implement);
            shape = shape.Merge(box);
        }
        return shape;
    }

    /// <summary>How far behind the working line an attached implement is.</summary>
    public static float BehindMetres(MountedImplements mounted, ImplementId implement)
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
}
