using FarmGame.Client.Shapes;
using Godot;
using static FarmGame.Client.Vehicles.Models.MachinePaints;
using static FarmGame.Client.Vehicles.Models.MachineShapes;

namespace FarmGame.Client.Vehicles.Models;

/// <summary>A four-wheel-drive tractor with a linkage at both ends, standing ahead of the working line.</summary>
internal static class TractorModel
{
    /// <summary>Where its front linkage holds an implement.</summary>
    public const float FrontCouplingZ = -7.35f;

    /// <summary>In the middle of the lamps on the cab's roof.</summary>
    public static readonly Vector3 Headlights = At(0, 2.93f, -4.2f);

    private const float RearAxle = -3;
    private const float FrontAxle = -5.9f;
    private const float RearRadius = 1, FrontRadius = 0.74f;
    private const float WheelX = 0.95f;

    public static void Add(ShapeBuilder shape)
    {
        Chassis(shape);
        Bonnet(shape);
        Cab(shape);
        Mudguards(shape);
        Linkages(shape);
        Fittings(shape);
    }

    private static void Chassis(ShapeBuilder shape)
    {
        shape.Block(At(-0.28f, 0.7f, -6.5f), At(0.28f, 1.25f, -2.6f), Dark);
        shape.Tube(At(-0.9f, RearRadius, RearAxle), At(0.9f, RearRadius, RearAxle), 0.2f, Dark);
        shape.Block(At(-0.85f, 0.65f, FrontAxle - 0.13f), At(0.85f, 0.85f, FrontAxle + 0.13f), Dark);
        // Fuel tank and steps.
        shape.Blocks(At(0.3f, 0.6f, -4.95f), At(0.82f, 1.25f, -4.12f), Dark, 0.05f);
        foreach (var side in Sides)
        {
            shape.DrivingWheel(side * WheelX, RearAxle, RearRadius, 0.66f);
            shape.DrivingWheel(side * WheelX, FrontAxle, FrontRadius, 0.52f);
        }
    }

    private static void Bonnet(ShapeBuilder shape)
    {
        Vector2[] outline = [new(-3.9f, 1.15f), new(-3.9f, 2.08f), new(-5.5f, 2), new(-6.35f, 1.84f), new(-6.68f, 1.6f), new(-6.72f, 1.05f), new(-6.5f, 0.98f)];
        shape.Extrude(Rounded(outline, 0.14f, 3), -0.5f, 0.5f, Vehicle, 0.07f, Narrow);
        shape.Block(At(-0.3f, 1.08f, -6.76f), At(0.3f, 1.55f, -6.6f), Dark, 0.03f);
        shape.Blocks(At(0.22f, 1.44f, -6.71f), At(0.4f, 1.54f, -6.5f), Headlight, 0.01f);
        // The grilles stand out a little from the bonnet's sides.
        shape.Extrude([new(-6.3f, 1.2f), new(-4.9f, 1.2f), new(-4.9f, 1.62f), new(-6.1f, 1.56f)], -0.51f, 0.51f, Dark, 0.01f, Narrow);

        // Towards the front and the top.
        static Vector3 Narrow(Vector3 at)
        {
            var forward = Mathf.Clamp((-3.95f - at.Z) / 2.8f, 0, 1);
            var up = Math.Max(0, at.Y - 1.7f);
            return at with { X = at.X * (1 - 0.18f * forward) * (1 - 0.45f * up) };
        }
    }

    private static void Cab(ShapeBuilder shape)
    {
        shape.Block(At(-0.8f, 1.2f, -4.02f), At(0.8f, 1.5f, -2.34f), Dark);
        shape.Extrude([new(-3.98f, 1.35f), new(-3.8f, 2.84f), new(-2.42f, 2.84f), new(-2.22f, 1.85f), new(-2.38f, 1.35f)], -0.8f, 0.8f, Glass, 0.02f, LeanIn);
        foreach (var side in Sides)
        {
            Pillar(At(side * 0.79f, 1.35f, -3.98f), At(side * 0.79f, 2.85f, -3.8f), 0.085f);
            Pillar(At(side * 0.8f, 1.4f, -2.98f), At(side * 0.8f, 2.85f, -3.02f), 0.08f);
            Pillar(At(side * 0.79f, 1.85f, -2.22f), At(side * 0.79f, 2.85f, -2.42f), 0.1f);
        }
        Vector2[] roof = [new(-4.12f, 2.86f), new(-4.05f, 3.02f), new(-3.7f, 3.13f), new(-2.45f, 3.13f), new(-2.14f, 3), new(-2.14f, 2.84f)];
        shape.Extrude(Rounded(roof, 0.08f, 2), -0.85f, 0.85f, Vehicle, 0.04f);

        void Pillar(Vector3 foot, Vector3 top, float thickness) => shape.Beam(LeanIn(foot), LeanIn(top), thickness, thickness, Dark);
        static Vector3 LeanIn(Vector3 at) => at with { X = at.X * (1 - 0.06f * Math.Max(0, at.Y - 1.3f)) };
    }

    private static void Mudguards(ShapeBuilder shape)
    {
        shape.Blocks(At(0.6f, 1.35f, -3.75f), At(0.72f, 2, -2.3f), Vehicle);
        foreach (var side in Sides)
        {
            Over(side, new Vector2(RearAxle, RearRadius), RearRadius + 0.07f, 0.65f, 0.06f, 12, 138, Vehicle);
            Over(side, new Vector2(FrontAxle, FrontRadius), FrontRadius + 0.06f, 0.46f, 0.035f, 25, 130, Dark);
        }

        void Over(int side, Vector2 axle, float radius, float width, float thickness, float fromDegrees, float toDegrees, Paint paint) =>
            shape.Mudguard(side * WheelX - width / 2, side * WheelX + width / 2, axle, radius, thickness, fromDegrees, toDegrees, paint);
    }

    private static void Linkages(ShapeBuilder shape)
    {
        foreach (var side in Sides)
        {
            shape.Beam(At(side * 0.3f, 0.75f, -2.7f), At(side * 0.42f, 0.62f, CouplingZ + 0.05f), 0.08f, 0.12f, Frame);
            shape.Beam(At(side * 0.3f, 0.75f, -6.4f), At(side * 0.42f, 0.6f, FrontCouplingZ), 0.08f, 0.12f, Frame);
        }
        shape.Beam(At(0, 1.25f, -2.6f), At(0, 1.1f, CouplingZ + 0.05f), 0.07f, 0.07f, Frame);
        shape.Block(At(-0.35f, 0.7f, -6.85f), At(0.35f, 1.1f, -6.45f), Dark, 0.04f);
        // Drawbar.
        shape.Beam(At(0, 0.52f, -2.8f), At(0, 0.5f, CouplingZ + 0.1f), 0.14f, 0.08f, Frame);
    }

    private static void Fittings(ShapeBuilder shape)
    {
        // Exhaust.
        shape.Tube(At(0.66f, 1.6f, -4.2f), At(0.66f, 2.55f, -4.2f), 0.1f, Dark);
        shape.Tube(At(0.66f, 2.55f, -4.2f), At(0.66f, 3.12f, -4.2f), 0.055f, Steel);
        shape.Tube(At(-0.55f, 3.1f, -2.55f), At(-0.55f, 3.3f, -2.55f), 0.06f, Beacon);
        // Work lights.
        shape.Blocks(At(0.51f, 2.88f, -4.14f), At(0.69f, 2.99f, -4.05f), Headlight, 0.015f);
        shape.Blocks(At(0.51f, 2.88f, -2.18f), At(0.69f, 2.98f, -2.1f), Headlight, 0.015f);
        shape.Blocks(At(0.98f, 1.55f, -2.02f), At(1.12f, 1.75f, -1.95f), TailLight, 0.015f);
        // Mirrors.
        foreach (var side in Sides) shape.Beam(At(side * 0.76f, 2.5f, -3.88f), At(side * 1.16f, 2.52f, -4.02f), 0.035f, 0.035f, Dark);
        shape.Blocks(At(1.09f, 2.15f, -4.08f), At(1.27f, 2.55f, -4.01f), Dark);
    }
}
