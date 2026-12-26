using FarmGame.Client.Shapes;
using Godot;

namespace FarmGame.Client.Scenery;

/// <summary>Flat strips along a line, for roads and rivers.</summary>
public static class Ribbon
{
    private const float StepMetres = 4;

    /// <summary>Adds a strip along the line's points (heights ignored), at the height <paramref name="heightAt"/> gives for each x and z.</summary>
    public static void Add(ShapeBuilder shape, IReadOnlyList<Vector3> line, float width, Color colour, Func<float, float, float> heightAt)
    {
        Vector3 Lift(Vector3 p) => new(p.X, heightAt(p.X, p.Z), p.Z);

        for (var i = 1; i < line.Count; i++)
        {
            var from = new Vector3(line[i - 1].X, 0, line[i - 1].Z);
            var along = new Vector3(line[i].X, 0, line[i].Z) - from;
            var side = along.Cross(Vector3.Up).Normalized() * width / 2;
            var steps = Math.Max(1, (int)MathF.Ceiling(along.Length() / StepMetres));
            for (var s = 0; s < steps; s++)
            {
                Vector3 a = from + along * s / steps, b = from + along * (s + 1) / steps;
                shape.Quad(Lift(a - side), Lift(b - side), Lift(b), Lift(a), Vector3.Up, colour);
                shape.Quad(Lift(a), Lift(b), Lift(b + side), Lift(a + side), Vector3.Up, colour);
            }
        }

        // A disc at each point closes the gaps at bends and junctions.
        const int sides = 12;
        foreach (var p in line)
            for (var i = 0; i < sides; i++)
            {
                Vector3 Rim(int k) => Lift(p + new Vector3(MathF.Cos(MathF.Tau * k / sides), 0, MathF.Sin(MathF.Tau * k / sides)) * width / 2);
                shape.Triangle(Lift(p), Rim(i), Rim(i + 1), Vector3.Up, colour);
            }
    }
}
