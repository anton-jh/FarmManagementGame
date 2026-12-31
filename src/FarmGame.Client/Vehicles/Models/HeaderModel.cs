using FarmGame.Client.Shapes;
using Godot;
using static FarmGame.Client.Vehicles.Models.MachinePaints;
using static FarmGame.Client.Vehicles.Models.MachineShapes;

namespace FarmGame.Client.Vehicles.Models;

/// <summary>A combine's header for cereals: knife, reel and intake auger. The crop meets it at the working line.</summary>
internal static class HeaderModel
{
    private static readonly Vector3 AugerAxis = new(0, 0.58f, 0.32f);
    private static readonly Vector3 ReelAxis = new(0, 1.12f, -0.42f);

    public static void Add(ShapeBuilder shape, float width)
    {
        var half = width / 2;
        Trough(shape, half);
        Auger(shape, half);
        Reel(shape, half);
    }

    private static void Trough(ShapeBuilder shape, float half)
    {
        shape.Extrude([new(0.95f, 0.18f), new(0.95f, 1.25f), new(0.85f, 1.32f), new(0.72f, 0.7f), new(0.45f, 0.22f), new(-0.55f, 0.16f), new(-0.55f, 0.1f), new(0.6f, 0.08f)], -half, half, Vehicle, 0.01f);
        shape.Block(At(-half, 1.22f, 0.8f), At(half, 1.4f, 1), Dark);
        // Knife.
        shape.Block(At(-half, 0.1f, -0.66f), At(half, 0.15f, -0.5f), Steel, 0);
        // Where the combine holds it.
        shape.Block(At(-0.8f, 0.4f, 0.9f), At(0.8f, 1.2f, 1.1f), Dark);
        // Crop dividers.
        foreach (var side in Sides) shape.SidePlate([new(-1.35f, 0.12f), new(-0.6f, 0.65f), new(0.3f, 1.3f), new(1, 1.3f), new(1, 0.12f)], side * half, 0.12f, Vehicle);
    }

    /// <summary>Winds from both ends towards the middle.</summary>
    private static void Auger(ShapeBuilder shape, float half)
    {
        const int turns = 10, stepsPerTurn = 10, steps = turns * stepsPerTurn;
        const float tube = 0.17f, flight = 0.3f, inner = 0.7f;
        var outer = half - 0.1f;
        shape.Tube(AugerAxis + Vector3.Left * outer, AugerAxis + Vector3.Right * outer, tube, Steel);
        foreach (var side in Sides)
        for (var i = 0; i < steps; i++)
        {
            Vector3 a = On(side, i, tube), b = On(side, i + 1, tube), c = On(side, i + 1, flight), d = On(side, i, flight);
            shape.Quad(a, b, c, d, Vector3.Right, Steel);
            shape.Quad(a, b, c, d, Vector3.Left, Steel);
        }

        Vector3 On(int side, int step, float radius)
        {
            var (sin, cos) = MathF.SinCos(MathF.Tau * step / stepsPerTurn * side);
            return AugerAxis + At(side * Mathf.Lerp(inner, outer, (float)step / steps), sin * radius, cos * radius);
        }
    }

    private static void Reel(ShapeBuilder shape, float half)
    {
        const int bats = 6, spiders = 5;
        const float radius = 0.52f;
        var end = half - 0.15f;
        shape.Tube(ReelAxis + Vector3.Left * end, ReelAxis + Vector3.Right * end, 0.06f, Dark);
        for (var bat = 0; bat < bats; bat++)
        {
            var (sin, cos) = MathF.SinCos(MathF.Tau * (bat + 0.3f) / bats);
            var middle = ReelAxis + At(0, sin, cos) * radius;
            shape.Beam(middle + Vector3.Left * end, middle + Vector3.Right * end, 0.06f, 0.07f, Implement);
            for (var i = 0; i < spiders; i++)
            {
                var across = Vector3.Right * Mathf.Lerp(-end, end, (float)i / (spiders - 1));
                shape.Beam(ReelAxis + across, middle + across, 0.03f, 0.05f, Dark);
            }
            for (var x = -end + 0.1f; x < end; x += 0.3f) shape.Beam(middle + Vector3.Right * x, middle + At(x, -0.2f, 0.04f), 0.015f, 0.02f, Steel);
        }
        foreach (var side in Sides) shape.Beam(At(side * (half - 0.1f), 1.35f, 0.9f), At(side * (half - 0.1f), 1.15f, -0.5f), 0.08f, 0.1f, Dark);
    }
}
