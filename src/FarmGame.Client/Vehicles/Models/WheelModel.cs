using FarmGame.Client.Shapes;
using Godot;

namespace FarmGame.Client.Vehicles.Models;

/// <summary>Wheels, standing on the ground.</summary>
internal static class WheelModel
{
    private const int Sides = 32;
    private const float RimShare = 0.58f;

    /// <summary>Lugs on each half of a driving tyre.</summary>
    private const int Lugs = 20;

    /// <summary>The outside of a driving tyre between its lugs, from the middle to the sidewall, as (share of the half width, share of the radius).</summary>
    private static readonly Vector2[] Casing = [new(0, 0.95f), new(0.6f, 0.94f), new(0.92f, 0.89f), new(1, 0.8f)];

    /// <summary>The top of a lug above the casing at the same places. It runs out into the sidewall.</summary>
    private static readonly Vector2[] LugTop = [new(0.03f, 1), new(0.6f, 0.99f), new(0.95f, 0.935f), new(1.01f, 0.8f)];

    /// <summary>A tyre with the angled lugs of tractors and combines.</summary>
    /// <param name="x">The middle of the wheel. Its outside is away from the machine.</param>
    public static void DrivingWheel(this ShapeBuilder shape, float x, float z, float radius, float width)
    {
        var centre = new Vector3(x, radius, z);
        var half = width / 2;
        var rim = radius * RimShare;
        Span<Vector2> tyre = stackalloc Vector2[2 * Casing.Length + 1];
        tyre[0] = new Vector2(-half * 0.8f, rim);
        tyre[^1] = new Vector2(half * 0.8f, rim);
        for (var i = 1; i < Casing.Length; i++)
        {
            var at = Casing[^i];
            tyre[i] = new Vector2(-half * at.X, radius * at.Y);
            tyre[^(i + 1)] = new Vector2(half * at.X, radius * at.Y);
        }
        tyre[Casing.Length] = new Vector2(0, radius * Casing[0].Y);
        shape.Turned(centre, tyre, Sides, MachinePaints.Tyre);
        Rim(shape, centre, half, rim);
        for (var i = 0; i < Lugs; i++)
        {
            Lug(shape, centre, radius, half, MathF.Tau * i / Lugs);
            Lug(shape, centre, radius, -half, MathF.Tau * (i + 0.5f) / Lugs);
        }
    }

    /// <summary>A tyre with grooves around it, for wheels that only roll.</summary>
    /// <inheritdoc cref="DrivingWheel" path="/param"/>
    public static void RollingWheel(this ShapeBuilder shape, float x, float z, float radius, float width)
    {
        var centre = new Vector3(x, radius, z);
        var half = width / 2;
        var rim = radius * RimShare;
        float shoulder = radius * 0.975f, groove = radius * 0.955f;
        shape.Turned(centre,
        [
            new(-half * 0.8f, rim), new(-half, radius * 0.8f), new(-half * 0.92f, radius * 0.92f), new(-half * 0.76f, shoulder),
            new(-half * 0.44f, radius), new(-half * 0.42f, groove), new(-half * 0.3f, groove), new(-half * 0.28f, radius),
            new(half * 0.28f, radius), new(half * 0.3f, groove), new(half * 0.42f, groove), new(half * 0.44f, radius),
            new(half * 0.76f, shoulder), new(half * 0.92f, radius * 0.92f), new(half, radius * 0.8f), new(half * 0.8f, rim),
        ], Sides, MachinePaints.Tyre);
        Rim(shape, centre, half, rim);
    }

    /// <summary>One lug from the middle of the tread over the shoulder, following the tyre. The middle meets the ground first when driving forwards.</summary>
    /// <param name="half">Half the tyre's width, negative for the left half.</param>
    /// <param name="angle">Where its end at the shoulder is, from straight back over the top.</param>
    private static void Lug(ShapeBuilder shape, Vector3 centre, float radius, float half, float angle)
    {
        const float thickness = 0.055f, sunk = 0.02f;
        var sweep = 0.9f * Math.Abs(half) / radius;
        for (var i = 0; i + 1 < LugTop.Length; i++)
        {
            Vector3 a = On(i, false, -1), b = On(i, false, 1), c = On(i, true, 1), d = On(i, true, -1);
            Vector3 e = On(i + 1, false, -1), f = On(i + 1, false, 1), g = On(i + 1, true, 1), h = On(i + 1, true, -1);
            var outward = (c + d + g + h) / 4 - (a + b + e + f) / 4;
            shape.Quad(d, c, g, h, outward, MachinePaints.TyreTread);
            shape.Quad(a, d, h, e, a - b, MachinePaints.TyreTread);
            shape.Quad(b, c, g, f, b - a, MachinePaints.TyreTread);
            if (i == 0) shape.Quad(a, b, c, d, Vector3.Left * half, MachinePaints.TyreTread);
        }

        Vector3 On(int place, bool top, int edge)
        {
            var at = top ? LugTop[place] : new Vector2(LugTop[place].X, Casing[place].Y - sunk);
            var (sin, cos) = MathF.SinCos(angle + sweep * (1 - LugTop[place].X) + edge * thickness / 2);
            return centre + new Vector3(half * at.X, radius * at.Y * sin, radius * at.Y * cos);
        }
    }

    /// <summary>Dished, and closed on the inside.</summary>
    private static void Rim(ShapeBuilder shape, Vector3 centre, float half, float radius)
    {
        ReadOnlySpan<Vector2> dish = [new(0.8f, 1), new(0.7f, 0.9f), new(0.25f, 0.78f), new(0.2f, 0.42f), new(0.5f, 0.34f), new(0.52f, 0)];
        Span<Vector2> outside = stackalloc Vector2[dish.Length];
        var isLeft = centre.X < 0;
        for (var i = 0; i < dish.Length; i++) outside[isLeft ? ^(i + 1) : i] = new Vector2((isLeft ? -half : half) * dish[i].X, radius * dish[i].Y);
        shape.Turned(centre, outside, Sides, MachinePaints.Rim);
        var inside = (isLeft ? half : -half) * 0.6f;
        shape.Turned(centre, isLeft ? [new(inside, radius), new(inside, 0)] : [new(inside, 0), new(inside, radius)], Sides, MachinePaints.Dark);
    }
}
