using FarmGame.Client.Shapes;
using FarmGame.Client.Style;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Vehicles;

/// <summary>
/// Vehicles and implements as simple 3D icons, in metres, facing -Z. The origin is on the ground at the working line: where the
/// implement meets the soil, or a combine's header meets the crop.
/// </summary>
public static class VehicleModels
{
    /// <summary>About how long a vehicle is, for standing it on a slope and keeping labels clear of it.</summary>
    public const float LengthMetres = 8;

    /// <summary>How far ahead of the working line an implement in front of a tractor is.</summary>
    public const float FrontMetres = 9.5f;

    /// <summary>How far behind each other implements are.</summary>
    public const float ImplementSpacingMetres = 3;

    /// <summary>A tractor stands ahead of the working line and a combine behind it, so an implement at the same place is attached to it.</summary>
    public static ArrayMesh Create(VehicleType vehicle)
    {
        var shape = new ShapeBuilder();
        switch (vehicle.Kind)
        {
            case VehicleKind.Tractor:
                Tractor(shape, new Vector3(0, 0, -4.4f));
                break;
            case VehicleKind.Combine:
                Combine(shape);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(vehicle), vehicle.Kind, null);
        }
        return shape.ToMesh(muted: false);
    }

    public static ArrayMesh Create(ImplementType implement)
    {
        var shape = new ShapeBuilder();
        var width = (float)(implement.Work?.WorkingWidthMetres ?? 0);
        switch (implement.Kind)
        {
            case ImplementKind.Tillage:
                Cultivator(shape, width);
                break;
            case ImplementKind.Seeding:
                Drill(shape, width);
                break;
            case ImplementKind.Harvesting:
                Header(shape, width);
                break;
            case ImplementKind.Trailer:
                Trailer(shape);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(implement), implement.Kind, null);
        }
        return shape.ToMesh(muted: false);
    }

    /// <param name="at">Under the rear axle.</param>
    private static void Tractor(ShapeBuilder shape, Vector3 at)
    {
        shape.Box(at + new Vector3(0, 0.8f, -1.5f), new Vector3(1, 0.5f, 4), Palette.VehicleDark);
        shape.Frustum(at + new Vector3(0, 1.2f, -2.3f), new Vector3(1.2f, 1, 2.4f), new Vector2(1, 2.3f), Palette.VehicleBody);
        shape.Frustum(at + new Vector3(0, 1.2f, -0.1f), new Vector3(1.7f, 1.6f, 1.8f), new Vector2(1.5f, 1.5f), Palette.VehicleGlass);
        shape.Box(at + new Vector3(0, 2.8f, -0.1f), new Vector3(1.8f, 0.25f, 1.9f), Palette.VehicleBody);
        shape.Cylinder(at + new Vector3(0.4f, 2.1f, -2.4f), Vector3.Up * 1.1f, 0.1f, 0.1f, 6, Palette.VehicleDark);
        foreach (var side in (ReadOnlySpan<int>)[-1, 1])
        {
            Wheel(shape, at + new Vector3(side * 1.15f, 0, 0), 1, 0.65f, side);
            Wheel(shape, at + new Vector3(side * 1, 0, -2.8f), 0.7f, 0.5f, side);
        }
        shape.Box(at + new Vector3(0, 0.6f, 2), new Vector3(0.25f, 0.25f, 3), Palette.VehicleDark);
    }

    private static void Cultivator(ShapeBuilder shape, float width)
    {
        foreach (var z in (ReadOnlySpan<float>)[-1.1f, -0.2f, 0.7f])
        {
            shape.Box(new Vector3(0, 0.75f, z), new Vector3(width, 0.25f, 0.25f), Palette.ImplementBody);
            for (var x = -width / 2 + 0.4f; x < width / 2; x += 1) shape.Box(new Vector3(x, 0, z), new Vector3(0.12f, 0.8f, 0.2f), Palette.VehicleMetal);
        }
        shape.Box(new Vector3(-width / 4, 0.85f, -0.2f), new Vector3(0.3f, 0.25f, 2), Palette.ImplementBody);
        shape.Box(new Vector3(width / 4, 0.85f, -0.2f), new Vector3(0.3f, 0.25f, 2), Palette.ImplementBody);
        shape.Cylinder(new Vector3(-width / 2, 0.35f, 1.5f), Vector3.Right * width, 0.35f, 0.35f, 8, Palette.VehicleDark);
    }

    private static void Drill(ShapeBuilder shape, float width)
    {
        shape.Frustum(new Vector3(0, 1, -0.2f), new Vector3(width * 0.8f, 1.1f, 0.9f), new Vector2(width * 0.9f, 1.6f), Palette.ImplementBody);
        shape.Box(new Vector3(0, 2.1f, -0.2f), new Vector3(width * 0.88f, 0.12f, 1.5f), Palette.VehicleMetal);
        shape.Box(new Vector3(0, 0.7f, 0), new Vector3(width, 0.25f, 0.4f), Palette.VehicleDark);
        for (var x = -width / 2 + 0.3f; x < width / 2; x += 0.6f) shape.Box(new Vector3(x, 0, 0.3f), new Vector3(0.08f, 0.8f, 0.3f), Palette.VehicleMetal);
        foreach (var side in (ReadOnlySpan<int>)[-1, 1]) Wheel(shape, new Vector3(side * (width / 2 - 0.2f), 0, -0.6f), 0.6f, 0.4f, side);
    }

    private static void Header(ShapeBuilder shape, float width)
    {
        shape.Box(new Vector3(0, 0.15f, 0.3f), new Vector3(width, 0.7f, 1), Palette.VehicleDark);
        shape.Cylinder(new Vector3(-width / 2, 1.1f, -0.3f), Vector3.Right * width, 0.5f, 0.5f, 6, Palette.VehicleMetal);
    }

    private static void Trailer(ShapeBuilder shape)
    {
        shape.Box(new Vector3(0, 0.7f, -0.6f), new Vector3(0.3f, 0.3f, 2.2f), Palette.VehicleDark);
        shape.Box(new Vector3(0, 0.9f, 3.6f), new Vector3(1.6f, 0.3f, 6.4f), Palette.VehicleDark);
        shape.Frustum(new Vector3(0, 1.2f, 3.6f), new Vector3(2.2f, 1.9f, 6.2f), new Vector2(2.6f, 6.6f), Palette.ImplementBody);
        foreach (var side in (ReadOnlySpan<int>)[-1, 1])
        foreach (var z in (ReadOnlySpan<float>)[3.4f, 5])
            Wheel(shape, new Vector3(side * 1.05f, 0, z), 0.7f, 0.5f, side);
    }

    private static void Combine(ShapeBuilder shape)
    {
        shape.Box(new Vector3(0, 0.6f, 1.6f), new Vector3(1.4f, 0.9f, 2.2f), Palette.VehicleDark);
        shape.Box(new Vector3(0, 1.1f, 5.2f), new Vector3(3, 2.2f, 6), Palette.VehicleBody);
        shape.Frustum(new Vector3(0, 3.3f, 5.6f), new Vector3(2.6f, 0.7f, 3.4f), new Vector2(3.1f, 3.8f), Palette.VehicleMetal);
        shape.Frustum(new Vector3(0, 1.8f, 1.9f), new Vector3(2, 1.9f, 1.5f), new Vector2(1.9f, 1.8f), Palette.VehicleGlass);
        shape.Box(new Vector3(0, 3.7f, 1.9f), new Vector3(2.2f, 0.2f, 2), Palette.VehicleBody);
        foreach (var side in (ReadOnlySpan<int>)[-1, 1])
        {
            Wheel(shape, new Vector3(side * 1.75f, 0, 3), 1.05f, 0.8f, side);
            Wheel(shape, new Vector3(side * 1.5f, 0, 7.2f), 0.7f, 0.5f, side);
        }
    }

    private static void Wheel(ShapeBuilder shape, Vector3 ground, float radius, float width, int side)
    {
        var centre = ground + Vector3.Up * radius;
        shape.Cylinder(centre - Vector3.Right * width / 2, Vector3.Right * width, radius, radius, 12, Palette.VehicleDark);
        shape.Cylinder(centre + Vector3.Right * side * width / 2, Vector3.Right * side * 0.05f, radius * 0.5f, radius * 0.45f, 10, Palette.VehicleMetal);
    }
}
