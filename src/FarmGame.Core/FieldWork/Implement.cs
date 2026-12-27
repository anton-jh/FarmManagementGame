using System.Text.Json;
using System.Text.Json.Serialization;
using FarmGame.Core.Collections;
using FarmGame.Core.Ground;

namespace FarmGame.Core.FieldWork;

[JsonConverter(typeof(JsonStringEnumConverter<ImplementKind>))]
public enum ImplementKind
{
    [JsonStringEnumMemberName("cultivator")] Cultivator,
    [JsonStringEnumMemberName("drill")] Drill,
    [JsonStringEnumMemberName("combine")] Combine,
}

[JsonConverter(typeof(ImplementIdJsonConverter))]
public readonly record struct ImplementId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>What a vehicle needs to work a field: how wide, how fast, which ground it can work and what it leaves behind.</summary>
public sealed record Implement(
    ImplementId Id, string Name, ImplementKind Kind, double WorkingWidthMetres, double SpeedKmPerHour, double TurnSeconds, ValueList<GroundCover> WorksOn, GroundCover Leaves);

internal sealed class ImplementIdJsonConverter : JsonConverter<ImplementId>
{
    public override ImplementId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && reader.GetString() is { Length: > 0 } value
            ? new ImplementId(value)
            : throw new JsonException("An implement's ID must be a word.");

    public override void Write(Utf8JsonWriter writer, ImplementId value, JsonSerializerOptions options) => writer.WriteStringValue(value.Value);
}
