using FarmGame.Core.Maps.Content;
using Godot;

namespace FarmGame.Client.Marks;

public static class FieldOutline
{
    /// <summary>Adds the edges of all of a field's parts and islands.</summary>
    public static void AddTo(ScreenLine line, Field field)
    {
        foreach (var part in field.Parts)
        foreach (var ring in part.Islands.Prepend(part.Outer))
            line.Add(ring.Select(p => new Vector2(p.X, p.Y)).ToArray(), closed: true);
    }
}
