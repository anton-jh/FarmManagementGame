using FarmGame.Client.Shapes;
using Godot;
using static FarmGame.Client.Vehicles.Models.MachinePaints;
using static FarmGame.Client.Vehicles.Models.MachineShapes;

namespace FarmGame.Client.Vehicles.Models;

/// <summary>Parts that implements working the soil have in common.</summary>
internal static class SoilToolModel
{
    /// <summary>The A-shaped frame a three-point linkage holds.</summary>
    /// <param name="linkageZ">Where the linkage holds it.</param>
    /// <param name="frameZ">Where it joins the implement's frame.</param>
    public static void Headstock(this ShapeBuilder shape, float linkageZ, float frameZ, float topMetres)
    {
        foreach (var side in Sides)
        {
            shape.Beam(At(side * 0.42f, 0.45f, linkageZ), At(side * 0.12f, topMetres + 0.05f, linkageZ), 0.08f, 0.1f, Implement);
            shape.Beam(At(side * 0.42f, 0.6f, linkageZ), At(side * 0.45f, 0.6f, frameZ), 0.09f, 0.1f, Implement);
            shape.Beam(At(side * 0.12f, topMetres, linkageZ), At(side * 0.4f, 0.75f, frameZ), 0.06f, 0.08f, Implement);
        }
        shape.Beam(At(-0.42f, 0.6f, linkageZ), At(0.42f, 0.6f, linkageZ), 0.08f, 0.1f, Implement);
    }

    /// <summary>A roller of steel rings on a tube, in two halves.</summary>
    public static void Packer(this ShapeBuilder shape, float width, float z, float radius)
    {
        const float spacing = 0.25f, gap = 0.05f;
        foreach (var side in Sides)
        {
            float from = side > 0 ? gap : -width / 2, to = side > 0 ? width / 2 : -gap;
            shape.Tube(At(from, radius, z), At(to, radius, z), radius * 0.72f, Dark);
            for (var x = from + 0.05f; x < to - 0.05f; x += spacing) shape.Tube(At(x, radius, z), At(x + 0.09f, radius, z), radius, Steel);
        }
    }

    /// <summary>A curved spring tine with a steel point.</summary>
    /// <param name="top">Where the frame holds it.</param>
    public static void Tine(this ShapeBuilder shape, Vector3 top)
    {
        var (x, y, z) = (top.X, top.Y, top.Z);
        shape.Rail(0.055f, Dark, At(x, y + 0.05f, z), At(x, y - 0.02f, z + 0.24f), At(x, y * 0.55f, z + 0.27f), At(x, 0.14f, z + 0.08f));
        shape.Beam(At(x, 0.18f, z + 0.1f), At(x, -0.02f, z - 0.1f), 0.1f, 0.03f, Steel);
    }
}
