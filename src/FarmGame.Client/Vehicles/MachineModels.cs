using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Vehicles;

/// <summary>The model of every type of vehicle and implement, and how they go together.</summary>
public sealed class MachineModels(FarmSimulation simulation)
{
    private readonly Dictionary<VehicleTypeId, ArrayMesh> _vehicles = simulation.VehicleTypes.ToDictionary(t => t.Id, VehicleModels.Create);
    private readonly Dictionary<ImplementTypeId, ArrayMesh> _implements = simulation.ImplementTypes.ToDictionary(t => t.Id, VehicleModels.Create);

    /// <summary>Without what is attached to it.</summary>
    public ArrayMesh Of(VehicleType vehicle) => _vehicles[vehicle.Id];

    public ArrayMesh Of(ImplementType implement) => _implements[implement.Id];

    /// <summary>The space a vehicle takes up with these implements attached, in metres from the working line.</summary>
    public Aabb ShapeOf(Vehicle vehicle, MountedImplements mounted)
    {
        var shape = Of(vehicle.Type).GetAabb();
        for (var i = 0; i < mounted.Items.Count; i++)
        {
            var implement = mounted.Items[i].Implement;
            var box = Of(implement.Type).GetAabb();
            box.Position += Vector3.Back * BehindMetres(mounted, implement.Id);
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
