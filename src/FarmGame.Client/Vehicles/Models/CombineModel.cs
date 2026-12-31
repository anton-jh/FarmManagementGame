using FarmGame.Client.Shapes;
using Godot;
using static FarmGame.Client.Vehicles.Models.MachinePaints;
using static FarmGame.Client.Vehicles.Models.MachineShapes;

namespace FarmGame.Client.Vehicles.Models;

/// <summary>A combine harvester without its header, standing behind the working line.</summary>
internal static class CombineModel
{
    /// <summary>In the middle of the lamps on the cab's roof.</summary>
    public static readonly Vector3 Headlights = At(0, 3.59f, 0.6f);

    private const float FrontAxle = 3.2f;
    private const float RearAxle = 7.1f;

    public static void Add(ShapeBuilder shape)
    {
        Chassis(shape);
        Body(shape);
        GrainTank(shape);
        Cab(shape);
        LadderAndPlatform(shape);
        UnloadingAuger(shape);
        Fittings(shape);
    }

    private static void Chassis(ShapeBuilder shape)
    {
        // Feeder house, between the header and the body.
        shape.Beam(At(0, 0.75f, 0.85f), At(0, 1.75f, 3), 1.45f, 0.7f, Dark);
        shape.Block(At(-0.95f, 0.85f, 2.7f), At(0.95f, 2.2f, 8), Dark, 0.05f);
        shape.Tube(At(-1.4f, 1, FrontAxle), At(1.4f, 1, FrontAxle), 0.24f, Dark);
        shape.Block(At(-1.1f, 0.6f, RearAxle - 0.13f), At(1.1f, 0.82f, RearAxle + 0.13f), Dark);
        foreach (var side in Sides)
        {
            shape.DrivingWheel(side * 1.5f, FrontAxle, 1.02f, 0.82f);
            shape.DrivingWheel(side * 1.3f, RearAxle, 0.7f, 0.52f);
        }
        // Straw chopper.
        shape.Extrude([new(8, 0.95f), new(8.75f, 0.85f), new(9.05f, 1.15f), new(8.75f, 1.75f), new(8, 1.75f)], -0.95f, 0.95f, Dark, 0.04f);
    }

    private static void Body(ShapeBuilder shape)
    {
        // Cut out over the wheels.
        Vector2[] outline =
        [
            new(2.45f, 2.12f), new(4.2f, 2.12f), new(4.5f, 1.3f), new(6.05f, 1.22f), new(6.35f, 1.62f), new(7.75f, 1.62f),
            new(8.45f, 1.5f), new(8.85f, 2.1f), new(8.55f, 2.85f), new(7.8f, 3.2f), new(2.45f, 3.2f),
        ];
        shape.Extrude(Rounded(outline, 0.16f, 3), -1.5f, 1.5f, Vehicle, 0.07f, at => at with { X = at.X * (1 - 0.1f * Math.Max(0, at.Y - 2.6f)) });
        // Gaps between the panels.
        foreach (var z in (ReadOnlySpan<float>)[4.35f, 6.2f]) shape.Blocks(At(1.44f, 1.75f, z - 0.015f), At(1.506f, 2.6f, z + 0.015f), Dark, 0);
        shape.Blocks(At(1.44f, 2.1f, 4.4f), At(1.508f, 2.18f, 8.4f), Dark, 0);
        // Engine deck and exhaust.
        shape.Block(At(-1.2f, 3.15f, 6), At(1.2f, 3.5f, 7.7f), Dark, 0.06f);
        shape.Tube(At(0.8f, 3.4f, 6.4f), At(0.8f, 3.95f, 6.4f), 0.08f, Steel);
    }

    /// <summary>With its extensions folded up and open at the top.</summary>
    private static void GrainTank(ShapeBuilder shape)
    {
        const float low = 3.15f, high = 3.85f, front = 2.75f, back = 5.7f, frontTop = 2.65f, backTop = 5.85f, lowX = 1.2f, highX = 1.42f, thickness = 0.05f;
        shape.Block(At(-lowX, 3.1f, front), At(lowX, 3.24f, back), Dark, 0);
        foreach (var side in Sides) shape.Plate(At(side * lowX, low, front), At(side * lowX, low, back), At(side * highX, high, backTop), At(side * highX, high, frontTop), Vector3.Left * side * thickness, Frame);
        shape.Plate(At(-lowX, low, front), At(lowX, low, front), At(highX, high, frontTop), At(-highX, high, frontTop), Vector3.Back * thickness, Frame);
        shape.Plate(At(-lowX, low, back), At(lowX, low, back), At(highX, high, backTop), At(-highX, high, backTop), Vector3.Forward * thickness, Frame);
        // Filling auger.
        shape.Tube(At(0, 3.2f, 4.3f), At(0, 3.95f, 4.1f), 0.13f, Steel);
    }

    private static void Cab(ShapeBuilder shape)
    {
        shape.Block(At(-0.98f, 1.75f, 1.15f), At(0.98f, 1.95f, 2.5f), Dark);
        shape.Extrude([new(1.12f, 1.92f), new(0.82f, 2.75f), new(0.98f, 3.5f), new(2.42f, 3.5f), new(2.42f, 1.92f)], -0.95f, 0.95f, Glass, 0.02f, LeanIn);
        foreach (var side in Sides)
        {
            shape.Rail(0.07f, Dark, LeanIn(At(side * 0.95f, 1.92f, 1.12f)), LeanIn(At(side * 0.95f, 2.75f, 0.82f)), LeanIn(At(side * 0.95f, 3.5f, 0.98f)));
            shape.Rail(0.09f, Dark, LeanIn(At(side * 0.95f, 1.92f, 2.05f)), LeanIn(At(side * 0.95f, 3.5f, 2.05f)));
        }
        shape.Extrude(Rounded([new(0.7f, 3.5f), new(0.78f, 3.68f), new(1.1f, 3.78f), new(2.45f, 3.78f), new(2.55f, 3.5f)], 0.08f, 2), -1, 1, Vehicle, 0.04f);

        static Vector3 LeanIn(Vector3 at) => at with { X = at.X * (1 - 0.05f * Math.Max(0, at.Y - 1.9f)) };
    }

    private static void LadderAndPlatform(ShapeBuilder shape)
    {
        shape.Block(At(-1.55f, 1.92f, 1.55f), At(-0.95f, 2, 2.7f), Frame);
        foreach (var z in (ReadOnlySpan<float>)[1.6f, 2.05f]) shape.Beam(At(-1.75f, 0.55f, z), At(-1.5f, 1.95f, z), 0.05f, 0.07f, Frame);
        for (var step = 0; step < 4; step++)
        {
            float x = -1.7f + step * 0.055f, y = 0.65f + step * 0.33f;
            shape.Block(At(x - 0.1f, y, 1.6f), At(x + 0.1f, y + 0.05f, 2.05f), Steel, 0);
        }
        shape.Rail(0.04f, Steel, At(-1.53f, 2, 1.58f), At(-1.53f, 2.95f, 1.58f));
        shape.Rail(0.04f, Steel, At(-1.53f, 2, 2.6f), At(-1.53f, 2.95f, 2.6f), At(-1.53f, 2.95f, 2.1f), At(-1.53f, 2, 2.1f));
    }

    /// <summary>Folded back along the left side.</summary>
    private static void UnloadingAuger(ShapeBuilder shape)
    {
        const float x = -1.42f;
        shape.Tube(At(x, 2.9f, 3), At(x, 3.45f, 3), 0.22f, Dark);
        shape.Tube(At(x, 3.35f, 3), At(x, 3.45f, 8.7f), 0.19f, Vehicle);
        shape.Beam(At(x, 3.45f, 8.65f), At(x, 3.1f, 9), 0.32f, 0.3f, Dark);
    }

    private static void Fittings(ShapeBuilder shape)
    {
        shape.Blocks(At(0.58f, 3.53f, 0.66f), At(0.82f, 3.65f, 0.78f), Headlight, 0.015f);
        shape.Blocks(At(1.16f, 2.2f, 8.75f), At(1.34f, 2.45f, 8.86f), TailLight, 0.015f);
        // Mirrors.
        shape.Blocks(At(1.34f, 2.85f, 0.65f), At(1.56f, 3.4f, 0.73f), Dark);
        foreach (var side in Sides)
        {
            shape.Beam(At(side * 0.9f, 3.45f, 0.95f), At(side * 1.45f, 3.4f, 0.7f), 0.04f, 0.04f, Dark);
            shape.Tube(At(side * 0.8f, 3.76f, 2.3f), At(side * 0.8f, 3.96f, 2.3f), 0.065f, Beacon);
        }
    }
}
