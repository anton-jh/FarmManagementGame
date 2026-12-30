using Godot;

namespace FarmGame.Client.Hud;

/// <summary>Finds a place for a new window along the top, as far right as it is clear of what is on the screen already.</summary>
public static class WindowPlacement
{
    /// <param name="areaWidth">The width of the area for windows. The place is inside it if the window fits.</param>
    /// <param name="taken">What to keep clear of. If there is no room, the place that covers the least of it is used.</param>
    public static Vector2 Find(float areaWidth, Vector2 size, IReadOnlyList<Rect2> taken)
    {
        var last = Math.Max(0, areaWidth - size.X - HudTheme.Gap);
        // The best place touches the right edge or something that is taken.
        return taken.Select(r => r.Position.X - HudTheme.Gap - size.X).Append(last)
            .Select(x => new Rect2(Math.Clamp(x, 0, last), HudTheme.Gap, size))
            .OrderBy(place => taken.Sum(r => place.Intersection(r.Grow(HudTheme.Gap)).Area))
            .ThenByDescending(place => place.Position.X)
            .First().Position;
    }
}
