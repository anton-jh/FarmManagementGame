using System.Text.Json;
using System.Text.Json.Serialization;

namespace FarmGame.Core.Serialization;

/// <summary>Reads and writes an ID that is a word.</summary>
internal abstract class WordJsonConverter<TId>(string what, Func<string, TId> create, Func<TId, string> wordOf) : JsonConverter<TId>
{
    public override TId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.String && reader.GetString() is { Length: > 0 } word ? create(word) : throw new JsonException($"The ID of {what} must be a word.");

    public override void Write(Utf8JsonWriter writer, TId value, JsonSerializerOptions options) => writer.WriteStringValue(wordOf(value));
}
