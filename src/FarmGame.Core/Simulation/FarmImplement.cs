using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Simulation;

/// <summary>Somewhere on a field where something stands. Work there has to stop for it (07, Blocking).</summary>
public sealed record FieldSpot(FieldId Field, VehiclePose Pose);

/// <summary>All there is to know about an implement. Its number comes from the ones of its type before it.</summary>
/// <param name="LoadGrams">Null if it isn't a trailer.</param>
internal sealed record FarmImplementState(ImplementTypeId Type, long? LoadGrams, FieldSpot? LeftAt);

/// <summary>An implement the farm has, and where it is while no vehicle has it. A vehicle that has attached it knows so itself.</summary>
public sealed class FarmImplement
{
    /// <param name="load">What it carries, if it is a trailer.</param>
    internal FarmImplement(Implement implement, GrainContainer? load) => (Implement, Load) = (implement, load);

    internal FarmImplementState ToState() => new(Implement.Type.Id, Load?.Grams, LeftAt);

    public Implement Implement { get; }

    /// <summary>The grain on a trailer, or null for anything else.</summary>
    public GrainContainer? Load { get; }

    /// <summary>Where it was left on a field, or null if it is attached or in the farmyard.</summary>
    public FieldSpot? LeftAt { get; internal set; }

    internal IEnumerable<long> StateToHash() =>
        [Load?.Grams ?? -1, LeftAt?.Field.Value ?? -1, BitConverter.DoubleToInt64Bits(LeftAt?.Pose.XPx ?? 0), BitConverter.DoubleToInt64Bits(LeftAt?.Pose.YPx ?? 0)];
}
