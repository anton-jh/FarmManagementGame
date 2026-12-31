using FarmGame.Client.Shapes;
using FarmGame.Client.Vehicles.Models;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Vehicles;

/// <summary>
/// Makes the models of vehicles and implements, in metres, facing -Z. The origin is on the ground at the working line: where the
/// implement meets the soil, or a combine's header meets the crop.
/// </summary>
public static class VehicleModels
{
    /// <summary>About how long a vehicle is, for standing it on a slope and keeping labels clear of it.</summary>
    public const float LengthMetres = 8;

    /// <summary>How far ahead of the working line an implement in front of a tractor is, so that it meets the tractor's front linkage.</summary>
    public const float FrontMetres = FrontCultivatorModel.CouplingMetres - TractorModel.FrontCouplingZ;

    /// <summary>How far behind each other implements are.</summary>
    public const float ImplementSpacingMetres = 3;

    /// <summary>Bevels and round parts look smooth. Corners don't.</summary>
    private const float SmoothDegrees = 50;

    /// <summary>A tractor stands ahead of the working line and a combine behind it, so an implement at the same place is attached to it.</summary>
    public static ArrayMesh Create(VehicleType vehicle)
    {
        var shape = new ShapeBuilder { SmoothDegrees = SmoothDegrees };
        switch (vehicle.Kind)
        {
            case VehicleKind.Tractor:
                TractorModel.Add(shape);
                break;
            case VehicleKind.Combine:
                CombineModel.Add(shape);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(vehicle), vehicle.Kind, null);
        }
        return shape.ToMesh(muted: false);
    }

    /// <summary>Where a vehicle's light comes from.</summary>
    public static Vector3 HeadlightsOf(VehicleType vehicle) => vehicle.Kind switch
    {
        VehicleKind.Tractor => TractorModel.Headlights,
        VehicleKind.Combine => CombineModel.Headlights,
        _ => throw new ArgumentOutOfRangeException(nameof(vehicle), vehicle.Kind, null),
    };

    public static ArrayMesh Create(ImplementType implement)
    {
        var shape = new ShapeBuilder { SmoothDegrees = SmoothDegrees };
        var width = (float)(implement.Work?.WorkingWidthMetres ?? 0);
        switch (implement.Shape)
        {
            case ImplementShape.Cultivator:
                CultivatorModel.Add(shape, width);
                break;
            case ImplementShape.FrontCultivator:
                FrontCultivatorModel.Add(shape, width);
                break;
            case ImplementShape.PowerHarrow:
                PowerHarrowModel.Add(shape, width);
                break;
            case ImplementShape.SeedDrill:
                SeedDrillModel.Add(shape, width);
                break;
            case ImplementShape.Header:
                HeaderModel.Add(shape, width);
                break;
            case ImplementShape.Trailer:
                TrailerModel.Add(shape);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(implement), implement.Shape, null);
        }
        return shape.ToMesh(muted: false);
    }
}
