using FarmGame.Client.Terrain;
using FarmGame.Core.Maps.Content;
using Godot;

namespace FarmGame.Client.Scenery;

/// <summary>Where the map's watercourses are and how high their water stands.</summary>
public sealed class WaterSurface(MapSurface surface, IEnumerable<Watercourse> watercourses)
{
    private const float DepthMetres = 2;

    private readonly (Vector3[] Line, float HalfWidth)[] _courses =
        watercourses.Select(w => (w.Points.Select(p => surface.At(p, DepthMetres)).ToArray(), (float)w.WidthMetres / 2)).ToArray();

    /// <summary>The centre lines, at the water's height.</summary>
    public IEnumerable<(Vector3[] Line, float Width)> Courses => _courses.Select(c => (c.Line, c.HalfWidth * 2));

    /// <summary>The nearest water: how far its bank is (negative in the water) and how high it stands. Null when the map has none.</summary>
    public (float BankDistance, float Level)? Nearest(float x, float z)
    {
        (float BankDistance, float Level)? best = null;
        foreach (var (line, halfWidth) in _courses)
        {
            for (var i = 1; i < line.Length; i++)
            {
                Vector2 a = new(line[i - 1].X, line[i - 1].Z), b = new(line[i].X, line[i].Z), p = new(x, z);
                var t = Mathf.Clamp((p - a).Dot(b - a) / (b - a).LengthSquared(), 0, 1);
                var distance = p.DistanceTo(a.Lerp(b, t)) - halfWidth;
                if (best is null || distance < best.Value.BankDistance) best = (distance, Mathf.Lerp(line[i - 1].Y, line[i].Y, t));
            }
        }
        return best;
    }
}
