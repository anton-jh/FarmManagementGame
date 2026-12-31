using FarmGame.Client.Shapes;
using Godot;
using static FarmGame.Client.Vehicles.Models.MachinePaints;
using static FarmGame.Client.Vehicles.Models.MachineShapes;

namespace FarmGame.Client.Vehicles.Models;

/// <summary>A tipping trailer on two axles, open at the top.</summary>
internal static class TrailerModel
{
    private const float Front = 0.3f, Back = 7;
    private const float Floor = 1.15f, Top = 2.95f;

    /// <summary>Half the width of the body at its floor and at its top. It is longer at the top too.</summary>
    private const float FloorX = 1.12f, TopX = 1.24f, Overhang = 0.1f;

    public static void Add(ShapeBuilder shape)
    {
        Chassis(shape);
        Body(shape);
        // Tail lights on a bar, and a hatch for the grain.
        shape.Block(At(-1.15f, 0.78f, Back - 0.05f), At(1.15f, 0.98f, Back + 0.02f), Dark);
        shape.Blocks(At(0.72f, 0.72f, Back), At(1.12f, 0.92f, Back + 0.08f), TailLight, 0.015f);
        shape.Block(At(-0.25f, 1.5f, Back + 0.09f), At(0.25f, 1.95f, Back + 0.16f), Frame, 0.01f);
    }

    private static void Chassis(ShapeBuilder shape)
    {
        const float radius = 0.62f;
        shape.Blocks(At(0.35f, 0.85f, 0.1f), At(0.5f, 1.12f, Back - 0.1f), Dark);
        foreach (var side in Sides) shape.Beam(At(side * 0.42f, 0.95f, 0.2f), At(side * 0.05f, 0.62f, CouplingZ + 0.3f), 0.12f, 0.18f, Dark);
        shape.Beam(At(0, 0.6f, CouplingZ + 0.35f), At(0, 0.52f, CouplingZ - 0.05f), 0.16f, 0.14f, Dark);
        // Tipping cylinder.
        shape.Tube(At(0, 0.95f, 0.5f), At(0, 1.15f, 0.15f), 0.13f, Steel);
        foreach (var z in (ReadOnlySpan<float>)[3.75f, 5.2f])
        {
            shape.Tube(At(-0.9f, radius, z), At(0.9f, radius, z), 0.08f, Dark);
            foreach (var side in Sides) shape.RollingWheel(side * 0.98f, z, radius, 0.5f);
        }
    }

    private static void Body(ShapeBuilder shape)
    {
        const float wall = 0.06f, rim = 0.07f;
        const int ribs = 9;
        shape.Block(At(-FloorX, Floor - 0.02f, Front), At(FloorX, Floor + 0.1f, Back), Implement);
        foreach (var side in Sides)
        {
            shape.Plate(At(side * FloorX, Floor, Front), At(side * FloorX, Floor, Back), At(side * TopX, Top, Back + Overhang), At(side * TopX, Top, Front - Overhang), Vector3.Left * side * wall, Implement);
            for (var i = 0; i < ribs; i++)
            {
                var z = Mathf.Lerp(Front + 0.05f, Back - 0.05f, i / (ribs - 1f));
                shape.Beam(At(side * (FloorX + 0.03f), Floor, z), At(side * (TopX + 0.03f), Top, z), 0.07f, 0.11f, Implement);
            }
        }
        shape.Plate(At(-FloorX, Floor, Front), At(FloorX, Floor, Front), At(TopX, Top, Front - Overhang), At(-TopX, Top, Front - Overhang), Vector3.Back * wall, Implement);
        shape.Plate(At(-FloorX, Floor, Back), At(FloorX, Floor, Back), At(TopX, Top, Back + Overhang), At(-TopX, Top, Back + Overhang), Vector3.Forward * wall, Implement);
        shape.Blocks(At(TopX - rim, Top - 0.04f, Front - Overhang - rim), At(TopX + rim, Top + 0.08f, Back + Overhang + rim), Implement);
        foreach (var z in (ReadOnlySpan<float>)[Front - Overhang, Back + Overhang]) shape.Block(At(-TopX, Top - 0.04f, z - rim), At(TopX, Top + 0.08f, z + rim), Implement);
        foreach (var x in (ReadOnlySpan<float>)[-0.55f, 0.55f]) shape.Beam(At(x, Floor + 0.1f, Back + 0.1f), At(x, Top, Back + Overhang + 0.08f), 0.08f, 0.06f, Implement);
    }
}
