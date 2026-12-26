using FarmGame.Client.Shapes;
using FarmGame.Client.Style;
using FarmGame.Core.FieldWork;
using Godot;

namespace FarmGame.Client.Machines;

/// <summary>
/// Machines as simple 3D icons, in metres, facing -Z. The origin is on the ground at the working line: where the
/// implement meets the soil, or a combine's header meets the crop.
/// </summary>
public static class MachineModels
{
    /// <summary>About how long a machine is, for sizing it on screen.</summary>
    public const float LengthMetres = 8;

    public static ArrayMesh Create(Implement implement)
    {
        var shape = new ShapeBuilder();
        var width = (float)implement.WorkingWidthMetres;
        switch (implement.Kind)
        {
            case ImplementKind.Combine:
                Combine(shape, width);
                break;
            case ImplementKind.Cultivator:
                Tractor(shape, new Vector3(0, 0, -4.4f));
                Cultivator(shape, width);
                break;
            case ImplementKind.Drill:
                Tractor(shape, new Vector3(0, 0, -4.4f));
                Drill(shape, width);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(implement), implement.Kind, null);
        }
        return shape.ToMesh(muted: false);
    }

    /// <param name="at">Under the rear axle.</param>
    private static void Tractor(ShapeBuilder shape, Vector3 at)
    {
        shape.Box(at + new Vector3(0, 0.8f, -1.5f), new Vector3(1, 0.5f, 4), Palette.MachineDark);
        shape.Frustum(at + new Vector3(0, 1.2f, -2.3f), new Vector3(1.2f, 1, 2.4f), new Vector2(1, 2.3f), Palette.MachineBody);
        shape.Frustum(at + new Vector3(0, 1.2f, -0.1f), new Vector3(1.7f, 1.6f, 1.8f), new Vector2(1.5f, 1.5f), Palette.MachineGlass);
        shape.Box(at + new Vector3(0, 2.8f, -0.1f), new Vector3(1.8f, 0.25f, 1.9f), Palette.MachineBody);
        shape.Cylinder(at + new Vector3(0.4f, 2.1f, -2.4f), Vector3.Up * 1.1f, 0.1f, 0.1f, 6, Palette.MachineDark);
        foreach (var side in (ReadOnlySpan<int>)[-1, 1])
        {
            Wheel(shape, at + new Vector3(side * 1.15f, 0, 0), 1, 0.65f, side);
            Wheel(shape, at + new Vector3(side * 1, 0, -2.8f), 0.7f, 0.5f, side);
        }
        shape.Box(at + new Vector3(0, 0.6f, 2), new Vector3(0.25f, 0.25f, 3), Palette.MachineDark);
    }

    private static void Cultivator(ShapeBuilder shape, float width)
    {
        foreach (var z in (ReadOnlySpan<float>)[-1.1f, -0.2f, 0.7f])
        {
            shape.Box(new Vector3(0, 0.75f, z), new Vector3(width, 0.25f, 0.25f), Palette.ImplementBody);
            for (var x = -width / 2 + 0.4f; x < width / 2; x += 1) shape.Box(new Vector3(x, 0, z), new Vector3(0.12f, 0.8f, 0.2f), Palette.MachineMetal);
        }
        shape.Box(new Vector3(-width / 4, 0.85f, -0.2f), new Vector3(0.3f, 0.25f, 2), Palette.ImplementBody);
        shape.Box(new Vector3(width / 4, 0.85f, -0.2f), new Vector3(0.3f, 0.25f, 2), Palette.ImplementBody);
        shape.Cylinder(new Vector3(-width / 2, 0.35f, 1.5f), Vector3.Right * width, 0.35f, 0.35f, 8, Palette.MachineDark);
    }

    private static void Drill(ShapeBuilder shape, float width)
    {
        shape.Frustum(new Vector3(0, 1, -0.2f), new Vector3(width * 0.8f, 1.1f, 0.9f), new Vector2(width * 0.9f, 1.6f), Palette.ImplementBody);
        shape.Box(new Vector3(0, 2.1f, -0.2f), new Vector3(width * 0.88f, 0.12f, 1.5f), Palette.MachineMetal);
        shape.Box(new Vector3(0, 0.7f, 0), new Vector3(width, 0.25f, 0.4f), Palette.MachineDark);
        for (var x = -width / 2 + 0.3f; x < width / 2; x += 0.6f) shape.Box(new Vector3(x, 0, 0.3f), new Vector3(0.08f, 0.8f, 0.3f), Palette.MachineMetal);
        foreach (var side in (ReadOnlySpan<int>)[-1, 1]) Wheel(shape, new Vector3(side * (width / 2 - 0.2f), 0, -0.6f), 0.6f, 0.4f, side);
    }

    private static void Combine(ShapeBuilder shape, float width)
    {
        shape.Box(new Vector3(0, 0.15f, 0.3f), new Vector3(width, 0.7f, 1), Palette.MachineDark);
        shape.Cylinder(new Vector3(-width / 2, 1.1f, -0.3f), Vector3.Right * width, 0.5f, 0.5f, 6, Palette.MachineMetal);
        shape.Box(new Vector3(0, 0.6f, 1.6f), new Vector3(1.4f, 0.9f, 2.2f), Palette.MachineDark);
        shape.Box(new Vector3(0, 1.1f, 5.2f), new Vector3(3, 2.2f, 6), Palette.MachineBody);
        shape.Frustum(new Vector3(0, 3.3f, 5.6f), new Vector3(2.6f, 0.7f, 3.4f), new Vector2(3.1f, 3.8f), Palette.MachineMetal);
        shape.Frustum(new Vector3(0, 1.8f, 1.9f), new Vector3(2, 1.9f, 1.5f), new Vector2(1.9f, 1.8f), Palette.MachineGlass);
        shape.Box(new Vector3(0, 3.7f, 1.9f), new Vector3(2.2f, 0.2f, 2), Palette.MachineBody);
        foreach (var side in (ReadOnlySpan<int>)[-1, 1])
        {
            Wheel(shape, new Vector3(side * 1.75f, 0, 3), 1.05f, 0.8f, side);
            Wheel(shape, new Vector3(side * 1.5f, 0, 7.2f), 0.7f, 0.5f, side);
        }
    }

    private static void Wheel(ShapeBuilder shape, Vector3 ground, float radius, float width, int side)
    {
        var centre = ground + Vector3.Up * radius;
        shape.Cylinder(centre - Vector3.Right * width / 2, Vector3.Right * width, radius, radius, 12, Palette.MachineDark);
        shape.Cylinder(centre + Vector3.Right * side * width / 2, Vector3.Right * side * 0.05f, radius * 0.5f, radius * 0.45f, 10, Palette.MachineMetal);
    }
}
