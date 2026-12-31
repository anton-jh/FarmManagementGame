using FarmGame.Client.Shapes;
using Godot;

namespace FarmGame.Client.Vehicles.Models;

/// <summary>Solids that several machines are made of.</summary>
internal static class MachineShapes
{
    private const int RoundSides = 12;

    /// <summary>Where anything behind a vehicle is coupled to it: ahead of the working line.</summary>
    public const float CouplingZ = -1.6f;

    /// <summary>Left and right.</summary>
    public static ReadOnlySpan<int> Sides => [-1, 1];

    public static Vector3 At(float x, float y, float z) => new(x, y, z);

    /// <summary>A bevelled block from its lowest to its highest corner.</summary>
    public static void Block(this ShapeBuilder shape, Vector3 low, Vector3 high, Paint paint, float bevel = 0.02f)
    {
        Vector2[] outline = [new(low.Z, low.Y), new(high.Z, low.Y), new(high.Z, high.Y), new(low.Z, high.Y)];
        shape.Extrude(bevel > 0 ? Rounded(outline, bevel, 1) : outline, low.X, high.X, paint, bevel);
    }

    /// <summary>A block and its mirror image on the left. The corners are for the right side.</summary>
    public static void Blocks(this ShapeBuilder shape, Vector3 low, Vector3 high, Paint paint, float bevel = 0.02f)
    {
        shape.Block(low, high, paint, bevel);
        shape.Block(At(-high.X, low.Y, low.Z), At(-low.X, high.Y, high.Z), paint, bevel);
    }

    public static void Tube(this ShapeBuilder shape, Vector3 from, Vector3 to, float radius, Paint paint) => shape.Cylinder(from, to - from, radius, radius, RoundSides, paint);

    /// <summary>A thin plate along the machine, half of its thickness on each side of <paramref name="x"/>.</summary>
    public static void SidePlate(this ShapeBuilder shape, IReadOnlyList<Vector2> outline, float x, float thickness, Paint paint) =>
        shape.Extrude(outline, x - thickness / 2, x + thickness / 2, paint, thickness / 5);

    /// <summary>A curved cover over a wheel.</summary>
    /// <param name="axle">(Z, Y) of the axle.</param>
    /// <param name="fromDegrees">From straight back (0) over the top (90) to straight ahead (180).</param>
    public static void Mudguard(this ShapeBuilder shape, float fromX, float toX, Vector2 axle, float radius, float thickness, float fromDegrees, float toDegrees, Paint paint)
    {
        const int steps = 12;
        var outline = new Vector2[2 * (steps + 1)];
        for (var i = 0; i <= steps; i++)
        {
            var (sin, cos) = MathF.SinCos(Mathf.DegToRad(Mathf.Lerp(fromDegrees, toDegrees, (float)i / steps)));
            outline[i] = axle + new Vector2(cos, sin) * radius;
            outline[^(i + 1)] = axle + new Vector2(cos, sin) * (radius + thickness);
        }
        shape.Extrude(outline, fromX, toX, paint, 0.012f);
    }

    /// <summary>An outline with its corners rounded.</summary>
    public static Vector2[] Rounded(ReadOnlySpan<Vector2> outline, float radius, int steps)
    {
        var rounded = new Vector2[outline.Length * (steps + 1)];
        for (var i = 0; i < outline.Length; i++)
        {
            Vector2 before = outline[(i + outline.Length - 1) % outline.Length], corner = outline[i], after = outline[(i + 1) % outline.Length];
            var cut = Math.Min(radius, 0.45f * Math.Min(before.DistanceTo(corner), corner.DistanceTo(after)));
            Vector2 from = corner.MoveToward(before, cut), to = corner.MoveToward(after, cut);
            for (var s = 0; s <= steps; s++)
            {
                var share = (float)s / steps;
                rounded[i * (steps + 1) + s] = from.Lerp(corner, share).Lerp(corner.Lerp(to, share), share);
            }
        }
        return rounded;
    }
}
