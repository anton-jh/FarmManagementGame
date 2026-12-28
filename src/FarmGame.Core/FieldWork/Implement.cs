using System.Text.Json;
using System.Text.Json.Serialization;
using FarmGame.Core.Collections;
using FarmGame.Core.Grain;
using FarmGame.Core.Ground;

namespace FarmGame.Core.FieldWork;

/// <summary>What an implement is for, broadly (07, Implements).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ImplementKind>))]
public enum ImplementKind
{
    [JsonStringEnumMemberName("tillage")] Tillage,
    [JsonStringEnumMemberName("seeding")] Seeding,
    [JsonStringEnumMemberName("harvesting")] Harvesting,
    [JsonStringEnumMemberName("trailer")] Trailer,
}

/// <summary>A kind of coupling that holds one implement.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<MountPoint>))]
public enum MountPoint
{
    [JsonStringEnumMemberName("header")] Header,
    [JsonStringEnumMemberName("frontThreePoint")] FrontThreePoint,
    [JsonStringEnumMemberName("rearThreePoint")] RearThreePoint,
    [JsonStringEnumMemberName("hitch")] Hitch,
}

[JsonConverter(typeof(ImplementIdJsonConverter))]
public readonly record struct ImplementId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>What an implement does to the ground.</summary>
/// <param name="SpeedKmPerHour">How fast it works, unless it has to go slower for ground that isn't finished yet.</param>
/// <param name="WorksOn">The ground it can work, which it turns into <paramref name="Leaves"/>.</param>
/// <param name="PassesOver">Ground it has no use for but can be driven over while it works.</param>
public sealed record GroundWork(
    double WorkingWidthMetres, double SpeedKmPerHour, double MinSpeedKmPerHour, double TurnSeconds, ValueList<GroundCover> WorksOn, GroundCover Leaves, ValueList<GroundCover>? PassesOver = null);

/// <summary>What a vehicle works a field or carries grain with.</summary>
/// <param name="Fits">The mounting points it can be attached to.</param>
/// <param name="ChangeSeconds">How long attaching or detaching it takes.</param>
/// <param name="Work">Null for a trailer, which never works.</param>
/// <param name="Tank">What a trailer holds. Null for anything else.</param>
/// <param name="Offers">Mounting points it has itself, for an implement right behind it.</param>
public sealed record Implement(
    ImplementId Id, string Name, ImplementKind Kind, ValueList<MountPoint> Fits, double ChangeSeconds, GroundWork? Work = null, TankConfig? Tank = null, ValueList<MountPoint>? Offers = null);

internal sealed class ImplementIdJsonConverter : JsonConverter<ImplementId>
{
    public override ImplementId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && reader.GetString() is { Length: > 0 } value
            ? new ImplementId(value)
            : throw new JsonException("An implement's ID must be a word.");

    public override void Write(Utf8JsonWriter writer, ImplementId value, JsonSerializerOptions options) => writer.WriteStringValue(value.Value);
}
