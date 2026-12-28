using System.Text.Json.Serialization;
using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Grain;
using FarmGame.Core.Serialization;

namespace FarmGame.Core.Simulation;

/// <summary>What a vehicle looks like. What it can do depends on its mounting points alone.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<VehicleKind>))]
public enum VehicleKind
{
    [JsonStringEnumMemberName("tractor")] Tractor,
    [JsonStringEnumMemberName("combine")] Combine,
}

[JsonConverter(typeof(VehicleTypeIdJsonConverter))]
public readonly record struct VehicleTypeId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>A kind of vehicle the farm can have any number of.</summary>
/// <param name="MountPoints">From front to back.</param>
/// <param name="Tank">Where it puts the grain it cuts. Every vehicle that can have a header needs one.</param>
public sealed record VehicleType(
    VehicleTypeId Id, string Name, VehicleKind Kind, double RoadSpeedKmPerHour, double FieldSpeedKmPerHour, ValueList<MountPoint> MountPoints, TankConfig? Tank = null);

internal sealed class VehicleTypeIdJsonConverter() : WordJsonConverter<VehicleTypeId>("a vehicle type", word => new VehicleTypeId(word), id => id.Value);
