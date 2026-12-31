using FarmGame.Client.Shapes;
using Godot;
using static FarmGame.Client.Vehicles.Models.MachinePaints;
using static FarmGame.Client.Vehicles.Models.MachineShapes;

namespace FarmGame.Client.Vehicles.Models;

/// <summary>A power harrow: upright rotors under a gear trough, driven by a shaft from the tractor, and a packer.</summary>
internal static class PowerHarrowModel
{
    public static void Add(ShapeBuilder shape, float width)
    {
        var half = width / 2;
        shape.Headstock(CouplingZ, -0.2f, 1.25f);
        shape.Extrude([new(-0.42f, 0.42f), new(-0.42f, 0.6f), new(-0.2f, 0.74f), new(0.1f, 0.74f), new(0.22f, 0.6f), new(0.22f, 0.42f)], -half, half, Implement, 0.03f);
        // Gearbox and drive shaft.
        shape.Block(At(-0.28f, 0.7f, -0.35f), At(0.28f, 1.05f, 0.15f), Dark, 0.05f);
        shape.Tube(At(0, 0.9f, -0.35f), At(0, 0.8f, CouplingZ), 0.07f, Dark);
        // Two blades on each rotor.
        for (var x = -half + 0.13f; x < half; x += 0.26f)
        foreach (var side in Sides)
            shape.Beam(At(x + side * 0.08f, 0.44f, -0.1f + side * 0.06f), At(x + side * 0.08f, 0, -0.06f + side * 0.06f), 0.03f, 0.06f, Steel);
        foreach (var side in Sides) shape.SidePlate([new(-0.6f, 0.1f), new(-0.45f, 0.62f), new(0.75f, 0.62f), new(0.5f, 0.1f)], side * (half + 0.025f), 0.05f, Implement);
        // Levelling bar.
        shape.Block(At(-half, 0.12f, 0.36f), At(half, 0.36f, 0.41f), Steel, 0);

        foreach (var x in (ReadOnlySpan<float>)[1, half - 0.5f])
        foreach (var side in Sides)
            shape.Beam(At(side * x, 0.72f, 0.05f), At(side * x, 0.62f, 0.8f), 0.08f, 0.1f, Implement);
        shape.Block(At(-half, 0.62f, 0.78f), At(half, 0.7f, 0.86f), Implement);
        shape.Packer(width, 0.85f, 0.27f);
    }
}
