using Godot;

namespace FarmGame.Client.Shapes;

/// <param name="Gloss">From 0 for dull to 1 for polished. Scenery doesn't show it.</param>
public readonly record struct Paint(Color Colour, float Gloss)
{
    public static implicit operator Paint(Color colour) => new(colour, 0);
}
