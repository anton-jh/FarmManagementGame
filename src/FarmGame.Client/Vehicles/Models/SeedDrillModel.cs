using FarmGame.Client.Shapes;
using Godot;
using static FarmGame.Client.Vehicles.Models.MachinePaints;
using static FarmGame.Client.Vehicles.Models.MachineShapes;

namespace FarmGame.Client.Vehicles.Models;

/// <summary>A mounted seed drill: a hopper across the whole width over disc coulters, and a light harrow behind them.</summary>
internal static class SeedDrillModel
{
    public static void Add(ShapeBuilder shape, float width)
    {
        var half = width / 2;
        shape.Headstock(CouplingZ, -0.6f, 1.25f);
        shape.Block(At(-half, 0.66f, -0.68f), At(half, 0.8f, -0.54f), Implement);
        shape.Block(At(-half, 0.66f, 0.1f), At(half, 0.78f, 0.22f), Implement);
        Hopper(shape, half * 0.88f);
        Coulters(shape, half);
        FollowingHarrow(shape, half);
        RowMarkers(shape, half - 0.02f);
    }

    private static void Hopper(ShapeBuilder shape, float half)
    {
        shape.Extrude([new(-0.35f, 0.95f), new(-0.75f, 1.45f), new(-0.78f, 1.85f), new(0.28f, 1.85f), new(0.25f, 1.45f), new(-0.05f, 0.95f)], -half, half, Implement, 0.04f);
        // Lid, metering unit and supports.
        shape.Extrude([new(-0.84f, 1.84f), new(-0.8f, 1.92f), new(-0.25f, 2.02f), new(0.3f, 1.92f), new(0.34f, 1.84f)], -half - 0.04f, half + 0.04f, Frame, 0.03f);
        shape.Block(At(-half, 0.86f, -0.32f), At(half, 0.98f, -0.08f), Steel, 0.01f);
        foreach (var x in (ReadOnlySpan<float>)[-half + 0.3f, 0, half - 0.3f]) shape.Block(At(x - 0.06f, 0.72f, -0.55f), At(x + 0.06f, 1.3f, -0.05f), Dark);
        // Loading platform.
        const float rail = 1.9f, back = 0.7f;
        shape.Block(At(-half, 1, 0.42f), At(half, 1.04f, 0.72f), Frame, 0);
        shape.Blocks(At(half - 0.06f, 0.75f, 0.12f), At(half, 1, back), Frame, 0);
        shape.Rail(0.035f, Steel, At(-half, 1.02f, back), At(-half, rail, back), At(half, rail, back), At(half, 1.02f, back));
        shape.Rail(0.035f, Steel, At(0, 1.02f, back), At(0, rail, back));
    }

    /// <summary>Discs in two rows, each with a seed tube and a press wheel.</summary>
    private static void Coulters(ShapeBuilder shape, float half)
    {
        var row = 0;
        for (var x = -half + 0.12f; x < half; x += 0.25f, row = 1 - row)
        {
            var z = row * 0.3f;
            shape.Tube(At(x, 0.18f, z), At(x + 0.03f, 0.18f, z), 0.19f, Steel);
            shape.Tube(At(x - 0.02f, 0.13f, z + 0.35f), At(x + 0.04f, 0.13f, z + 0.35f), 0.13f, Tyre);
            shape.Beam(At(x, 0.7f, z - 0.35f), At(x, 0.2f, z), 0.04f, 0.07f, Dark);
            shape.Beam(At(x, 0.25f, z), At(x, 0.13f, z + 0.35f), 0.03f, 0.04f, Dark);
            shape.Beam(At(x, 0.9f, -0.2f), At(x, 0.3f, z + 0.04f), 0.03f, 0.03f, Tyre);
        }
    }

    private static void FollowingHarrow(ShapeBuilder shape, float half)
    {
        shape.Block(At(-half, 0.52f, 0.96f), At(half, 0.58f, 1.02f), Frame, 0);
        for (var x = -half + 0.1f; x < half; x += 0.2f) shape.Beam(At(x, 0.55f, 1), At(x, 0.02f, 1.18f), 0.02f, 0.02f, Steel);
        foreach (var side in Sides) shape.Beam(At(side * (half - 0.4f), 0.72f, 0.15f), At(side * (half - 0.4f), 0.55f, 1), 0.05f, 0.07f, Implement);
    }

    /// <summary>Folded up.</summary>
    private static void RowMarkers(ShapeBuilder shape, float x)
    {
        foreach (var side in Sides)
        {
            shape.Beam(At(side * x, 0.75f, -0.6f), At(side * x, 2.15f, -0.6f), 0.07f, 0.08f, Implement);
            shape.Tube(At(side * x, 2.15f, -0.62f), At(side * x, 2.15f, -0.58f), 0.2f, Steel);
        }
    }
}
