using FarmGame.Client.Shapes;
using Godot;
using static FarmGame.Client.Vehicles.Models.MachinePaints;
using static FarmGame.Client.Vehicles.Models.MachineShapes;

namespace FarmGame.Client.Vehicles.Models;

/// <summary>A light cultivator carried in front of a tractor, so its headstock is at the back and its packer runs ahead.</summary>
internal static class FrontCultivatorModel
{
    /// <summary>How far behind its own middle the tractor's front linkage holds it.</summary>
    public const float CouplingMetres = 1.35f;

    public static void Add(ShapeBuilder shape, float width)
    {
        var half = width / 2;
        shape.Headstock(CouplingMetres, 0.5f, 1.15f);
        ReadOnlySpan<float> rows = [-0.15f, 0.45f];
        for (var row = 0; row < rows.Length; row++)
        {
            var z = rows[row];
            shape.Block(At(-half, 0.66f, z - 0.06f), At(half, 0.78f, z + 0.06f), Implement);
            for (var x = -half + 0.15f + row * 0.2f; x < half; x += 0.4f) shape.Tine(At(x, 0.68f, z));
        }
        foreach (var x in (ReadOnlySpan<float>)[1.1f, half - 0.3f])
        {
            shape.Blocks(At(x - 0.05f, 0.76f, -0.25f), At(x + 0.05f, 0.86f, 0.55f), Implement);
            foreach (var side in Sides) shape.Beam(At(side * x, 0.8f, -0.2f), At(side * x, 0.35f, -0.8f), 0.07f, 0.09f, Implement);
        }
        shape.Packer(width, -0.85f, 0.26f);
    }
}
