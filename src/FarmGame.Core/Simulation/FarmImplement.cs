using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Simulation;

/// <summary>Somewhere on a field where something stands. Work there has to stop for it (07, Blocking).</summary>
public sealed record FieldSpot(FieldId Field, VehiclePose Pose);

/// <summary>An implement the farm has, and where it is while no vehicle has it. A vehicle that has attached it knows so itself.</summary>
public sealed class FarmImplement
{
    private readonly VehiclePose _parking;

    /// <param name="parking">Its own place in the farmyard.</param>
    /// <param name="load">What it carries, if it is a trailer.</param>
    internal FarmImplement(Implement implement, VehiclePose parking, GrainContainer? load) => (Implement, _parking, Load) = (implement, parking, load);

    internal FarmImplement(FarmImplement other)
        : this(other.Implement, other._parking, other.Load is { } load ? new GrainContainer(load) : null) => LeftAt = other.LeftAt;

    public Implement Implement { get; }

    /// <summary>The grain on a trailer, or null for anything else.</summary>
    public GrainContainer? Load { get; }

    /// <summary>Where it was left on a field, or null if it is attached or in its place in the farmyard.</summary>
    public FieldSpot? LeftAt { get; internal set; }

    /// <summary>Where it stands while no vehicle has it.</summary>
    public VehiclePose Pose => LeftAt?.Pose ?? _parking;

    internal IEnumerable<long> StateToHash() =>
        [Load?.Grams ?? -1, LeftAt?.Field.Value ?? -1, BitConverter.DoubleToInt64Bits(Pose.XPx), BitConverter.DoubleToInt64Bits(Pose.YPx)];
}
