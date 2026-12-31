using Godot;

namespace FarmGame.Client.Shapes;

/// <param name="Gloss">From 0 for dull to 1 for polished. Scenery doesn't show it.</param>
/// <param name="Glow">How it shines at night, if it does.</param>
public readonly record struct Paint(Color Colour, float Gloss, Glow? Glow = null)
{
    public static implicit operator Paint(Color colour) => new(colour, 0);
}
