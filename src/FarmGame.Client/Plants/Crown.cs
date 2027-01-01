using Godot;

namespace FarmGame.Client.Plants;

/// <summary>A round part of a crown.</summary>
public readonly record struct Lobe(Vector3 Centre, Vector3 Radius)
{
    /// <summary>How far a point is from the centre: 1 on the surface.</summary>
    public float DepthOf(Vector3 at) => ((at - Centre) / Radius).Length();
}

/// <summary>A tree's crown as a whole, which decides how its parts are lit and coloured.</summary>
/// <param name="Around">The crown's rough outline.</param>
public sealed record Crown(Lobe Around, IReadOnlyList<Lobe> Lobes, Color Low, Color High)
{
    /// <summary>Points outwards, and a little up, so the crown looks round and soft whatever its faces do.</summary>
    public Vector3 NormalAt(Vector3 at) => ((at - Around.Centre) / (Around.Radius * Around.Radius) * Around.Radius.Y + Vector3.Up * 0.35f).Normalized();

    public Color ColourAt(Vector3 at) => Low.Lerp(High, Mathf.Clamp((at.Y - Around.Centre.Y) / Around.Radius.Y * 0.5f + 0.5f, 0, 1));
}
