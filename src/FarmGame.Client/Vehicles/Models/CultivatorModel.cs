using FarmGame.Client.Shapes;
using Godot;
using static FarmGame.Client.Vehicles.Models.MachinePaints;
using static FarmGame.Client.Vehicles.Models.MachineShapes;

namespace FarmGame.Client.Vehicles.Models;

/// <summary>A trailed cultivator in three sections, with levelling discs and a packer.</summary>
internal static class CultivatorModel
{
    /// <summary>Where the middle section ends and the outer ones begin.</summary>
    private const float FoldX = 1.24f;

    public static void Add(ShapeBuilder shape, float width)
    {
        var half = width / 2;
        FrameAndTines(shape, half);
        Drawbar(shape);
        Folding(shape);
        for (var x = -half + 0.3f; x < half; x += 0.6f)
        {
            shape.Tube(At(x, 0.25f, 0.98f), At(x + 0.03f, 0.25f, 1.02f), 0.23f, Steel);
            shape.Beam(At(x, 0.75f, 0.85f), At(x, 0.25f, 1), 0.04f, 0.05f, Dark);
        }
        foreach (var x in (ReadOnlySpan<float>)[0.6f, half - 0.6f])
        foreach (var side in Sides)
            shape.Beam(At(side * x, 0.85f, 0.9f), At(side * x, 0.4f, 1.5f), 0.07f, 0.1f, Implement);
        shape.Packer(width, 1.55f, 0.3f);
    }

    private static void FrameAndTines(ShapeBuilder shape, float half)
    {
        const float gap = 0.04f;
        ReadOnlySpan<float> rows = [-0.75f, -0.1f, 0.55f];
        for (var row = 0; row < rows.Length; row++)
        {
            var z = rows[row];
            shape.Block(At(-FoldX + gap, 0.7f, z - 0.06f), At(FoldX - gap, 0.83f, z + 0.06f), Implement);
            shape.Blocks(At(FoldX + gap, 0.7f, z - 0.06f), At(half, 0.83f, z + 0.06f), Implement);
            // Each row works between the tines of the others.
            for (var x = -half + 0.18f + row * 0.27f; x < half - 0.05f; x += 0.8f) shape.Tine(At(x, 0.72f, z));
        }
        foreach (var x in (ReadOnlySpan<float>)[FoldX - 0.2f, FoldX + 0.2f, half - 0.4f]) shape.Blocks(At(x - 0.05f, 0.8f, -0.85f), At(x + 0.05f, 0.92f, 0.95f), Implement);
    }

    private static void Drawbar(ShapeBuilder shape)
    {
        foreach (var side in Sides) shape.Beam(At(side * 0.95f, 0.85f, -0.75f), At(0, 0.55f, CouplingZ + 0.15f), 0.12f, 0.14f, Implement);
        shape.Beam(At(0, 0.55f, CouplingZ + 0.2f), At(0, 0.52f, CouplingZ - 0.05f), 0.16f, 0.14f, Dark);
    }

    /// <summary>The cylinders that lift the outer sections.</summary>
    private static void Folding(ShapeBuilder shape)
    {
        shape.Blocks(At(0.32f, 0.75f, -0.08f), At(0.48f, 1.3f, 0.08f), Implement);
        shape.Blocks(At(1.64f, 0.75f, -0.06f), At(1.76f, 1.08f, 0.06f), Implement);
        foreach (var side in Sides) shape.Tube(At(side * 0.35f, 1.2f, 0), At(side * 1.7f, 1, 0), 0.05f, Steel);
    }
}
