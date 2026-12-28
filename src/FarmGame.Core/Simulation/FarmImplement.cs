using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Simulation;

/// <summary>Somewhere on a field where something stands. Work there has to stop for it (07, Blocking).</summary>
public sealed record FieldSpot(FieldId Field, VehiclePose Pose);

/// <summary>An implement the farm has, and where it is while no vehicle has it. A vehicle that has attached it knows so itself.</summary>
public sealed class FarmImplement
{
    /// <param name="load">What it carries, if it is a trailer.</param>
    internal FarmImplement(Implement implement, GrainContainer? load) => (Implement, Load) = (implement, load);

    internal FarmImplement(FarmImplement other)
        : this(other.Implement, other.Load is { } load ? new GrainContainer(load) : null) => LeftAt = other.LeftAt;

    public Implement Implement { get; }

    /// <summary>The grain on a trailer, or null for anything else.</summary>
    public GrainContainer? Load { get; }

    /// <summary>Where it was left on a field, or null if it is attached or in the farmyard.</summary>
    public FieldSpot? LeftAt { get; internal set; }

    internal IEnumerable<long> StateToHash() =>
        [Load?.Grams ?? -1, LeftAt?.Field.Value ?? -1, BitConverter.DoubleToInt64Bits(LeftAt?.Pose.XPx ?? 0), BitConverter.DoubleToInt64Bits(LeftAt?.Pose.YPx ?? 0)];
}
