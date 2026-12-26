using System.Text.Json;
using System.Text.Json.Serialization;

namespace FarmGame.Core.Maps.Content;

/// <summary>An ID of one kind of map object: a positive number, unique among objects of that kind in one map.</summary>
public interface IMapId<TSelf> where TSelf : struct, IMapId<TSelf>
{
    int Value { get; }

    static abstract TSelf FromValue(int value);
}

[JsonConverter(typeof(MapIdJsonConverter<FieldId>))]
public readonly record struct FieldId(int Value) : IMapId<FieldId>
{
    public static FieldId FromValue(int value) => new(value);
    public override string ToString() => $"field {Value}";
}

[JsonConverter(typeof(MapIdJsonConverter<RoadNodeId>))]
public readonly record struct RoadNodeId(int Value) : IMapId<RoadNodeId>
{
    public static RoadNodeId FromValue(int value) => new(value);
    public override string ToString() => $"road node {Value}";
}

[JsonConverter(typeof(MapIdJsonConverter<RoadSegmentId>))]
public readonly record struct RoadSegmentId(int Value) : IMapId<RoadSegmentId>
{
    public static RoadSegmentId FromValue(int value) => new(value);
    public override string ToString() => $"road segment {Value}";
}

[JsonConverter(typeof(MapIdJsonConverter<EntranceId>))]
public readonly record struct EntranceId(int Value) : IMapId<EntranceId>
{
    public static EntranceId FromValue(int value) => new(value);
    public override string ToString() => $"entrance {Value}";
}

[JsonConverter(typeof(MapIdJsonConverter<BoundaryId>))]
public readonly record struct BoundaryId(int Value) : IMapId<BoundaryId>
{
    public static BoundaryId FromValue(int value) => new(value);
    public override string ToString() => $"boundary {Value}";
}

[JsonConverter(typeof(MapIdJsonConverter<FarmyardId>))]
public readonly record struct FarmyardId(int Value) : IMapId<FarmyardId>
{
    public static FarmyardId FromValue(int value) => new(value);
    public override string ToString() => $"farmyard {Value}";
}

[JsonConverter(typeof(MapIdJsonConverter<WoodId>))]
public readonly record struct WoodId(int Value) : IMapId<WoodId>
{
    public static WoodId FromValue(int value) => new(value);
    public override string ToString() => $"wood {Value}";
}

[JsonConverter(typeof(MapIdJsonConverter<WatercourseId>))]
public readonly record struct WatercourseId(int Value) : IMapId<WatercourseId>
{
    public static WatercourseId FromValue(int value) => new(value);
    public override string ToString() => $"watercourse {Value}";
}

[JsonConverter(typeof(MapIdJsonConverter<BuildingId>))]
public readonly record struct BuildingId(int Value) : IMapId<BuildingId>
{
    public static BuildingId FromValue(int value) => new(value);
    public override string ToString() => $"building {Value}";
}

/// <summary>Writes an ID as a plain JSON number.</summary>
public sealed class MapIdJsonConverter<TId> : JsonConverter<TId> where TId : struct, IMapId<TId>
{
    public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        TId.FromValue(PixelPointJsonConverter.ReadInt32(ref reader, "An ID"));

    public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options) => writer.WriteNumberValue(value.Value);
}
