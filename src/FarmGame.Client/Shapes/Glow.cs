using Godot;

namespace FarmGame.Client.Shapes;

/// <summary>What makes a painted part shine at night. The numbers are those in glow.gdshaderinc.</summary>
public enum GlowKind
{
    /// <summary>All night.</summary>
    Window = 1,

    /// <summary>While the machine's lamps are on.</summary>
    Lamp = 2,

    /// <summary>While the machine's beacons are on, in slow pulses.</summary>
    Beacon = 3,
}

/// <param name="Colour">The light it gives, which can differ from its paint.</param>
public readonly record struct Glow(GlowKind Kind, Color Colour);
