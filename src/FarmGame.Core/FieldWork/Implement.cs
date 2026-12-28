using FarmGame.Core.Collections;
using FarmGame.Core.Grain;

namespace FarmGame.Core.FieldWork;

public readonly record struct ImplementId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>What a vehicle works a field or carries grain with.</summary>
public sealed record Implement(ImplementId Id, string Name, ImplementType Type)
{
    public ImplementKind Kind => Type.Kind;

    public ValueList<MountPoint> Fits => Type.Fits;

    public double ChangeSeconds => Type.ChangeSeconds;

    /// <inheritdoc cref="ImplementType.Work"/>
    public GroundWork? Work => Type.Work;

    /// <inheritdoc cref="ImplementType.Tank"/>
    public TankConfig? Tank => Type.Tank;

    /// <inheritdoc cref="ImplementType.Offers"/>
    public ValueList<MountPoint>? Offers => Type.Offers;
}
