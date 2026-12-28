using FarmGame.Client.Shapes;
using Godot;

namespace FarmGame.Client.Scenery;

/// <summary>Flat areas on the ground, such as a farmyard.</summary>
public static class GroundArea
{
    private const float StepMetres = 4;

    /// <summary>Covers the inside of a closed ring of (x, z) points, at the height <paramref name="heightAt"/> gives for each x and z.</summary>
    public static void Add(ShapeBuilder shape, IReadOnlyList<Vector2> ring, Color colour, Func<float, float, float> heightAt)
    {
        // Between two neighbouring levels no edge starts or ends, so every part of the area there has four straight sides.
        var levels = new SortedSet<float>(ring.Select(p => p.Y));
        for (var z = levels.Min + StepMetres; z < levels.Max; z += StepMetres) levels.Add(z);
        foreach (var (top, bottom) in levels.Zip(levels.Skip(1)))
        {
            var sides = new List<(float Top, float Bottom)>();
            for (var i = 0; i < ring.Count; i++)
            {
                Vector2 a = ring[i], b = ring[(i + 1) % ring.Count];
                if (Math.Min(a.Y, b.Y) <= top && Math.Max(a.Y, b.Y) >= bottom) sides.Add((XAt(a, b, top), XAt(a, b, bottom)));
            }
            sides.Sort((a, b) => (a.Top + a.Bottom).CompareTo(b.Top + b.Bottom));
            for (var i = 0; i + 1 < sides.Count; i += 2) AddPart(sides[i], sides[i + 1], top, bottom);
        }

        void AddPart((float Top, float Bottom) left, (float Top, float Bottom) right, float top, float bottom)
        {
            var steps = Math.Max(1, (int)MathF.Ceiling(Math.Max(right.Top - left.Top, right.Bottom - left.Bottom) / StepMetres));
            for (var s = 0; s < steps; s++)
            {
                float from = (float)s / steps, to = (float)(s + 1) / steps;
                shape.Quad(
                    Lift(Mathf.Lerp(left.Top, right.Top, from), top), Lift(Mathf.Lerp(left.Top, right.Top, to), top),
                    Lift(Mathf.Lerp(left.Bottom, right.Bottom, to), bottom), Lift(Mathf.Lerp(left.Bottom, right.Bottom, from), bottom),
                    Vector3.Up, colour);
            }
        }

        Vector3 Lift(float x, float z) => new(x, heightAt(x, z), z);
    }

    private static float XAt(Vector2 a, Vector2 b, float y) => a.X + (b.X - a.X) * (y - a.Y) / (b.Y - a.Y);
}
