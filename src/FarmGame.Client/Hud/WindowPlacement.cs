using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Finds a place for a new window that keeps it clear of what is on the screen already.</summary>
public static class WindowPlacement
{
    /// <summary>How far around the clicked spot stays free.</summary>
    private const float SpotPx = 48;

    /// <param name="area">The size of the area for windows. The place is inside it if the window fits.</param>
    /// <param name="taken">What to keep clear of. If there is no room, the place that covers the least of it is used.</param>
    /// <param name="spot">Where the player clicked: as close to it as possible without covering it. Null for as far left as possible.</param>
    public static Vector2 Find(Vector2 area, Vector2 size, IReadOnlyList<Rect2> taken, Vector2? spot)
    {
        Rect2? keepFree = spot is { } at ? new Rect2(at.Round(), Vector2.Zero).Grow(SpotPx) : null;
        // The best place touches something: the edge of the area, something that is taken or the clicked spot.
        var edges = taken.Select(r => r.Grow(HudTheme.Gap)).ToList();
        var beside = keepFree is { } free ? [free, .. edges] : edges;
        var places =
            from x in Along(area.X, size.X, beside.Select(r => (r.Position.X, r.End.X)), spot?.X)
            from y in Along(area.Y, size.Y, beside.Select(r => (r.Position.Y, r.End.Y)), spot?.Y)
            select new Rect2(x, y, size);
        return places
            .OrderBy(p => keepFree is { } clicked && p.Intersects(clicked))
            .ThenBy(p => edges.Sum(r => p.Intersection(r).Area))
            .ThenBy(p => spot is { } near ? p.GetCenter().DistanceTo(near) : p.Position.X)
            .ThenBy(p => p.Position.Y)
            .First().Position;
    }

    /// <summary>The places to try in one direction: after and before each thing, level with its start, around the spot, and at both ends of the area.</summary>
    private static IEnumerable<float> Along(float area, float size, IEnumerable<(float From, float To)> things, float? spot)
    {
        var last = Math.Max(0, area - size - HudTheme.Gap);
        var first = Math.Min(HudTheme.Gap, last);
        return things.SelectMany(t => new[] { t.To, t.From - size, t.From + HudTheme.Gap })
            .Append(first).Append(last).Append(MathF.Round((spot ?? 0) - size / 2))
            .Select(p => Math.Clamp(p, first, last)).Distinct();
    }
}
