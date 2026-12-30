using System.Text.Json;
using System.Text.Json.Serialization;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Serialization;

/// <summary>Reads and writes an ID that is a number.</summary>
internal abstract class NumberJsonConverter<TId>(string what, Func<int, TId> create, Func<TId, int> numberOf) : JsonConverter<TId>
{
    public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => create(PixelPointJsonConverter.ReadInt32(ref reader, $"The ID of {what}"));

    public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options) => writer.WriteNumberValue(numberOf(value));
}
