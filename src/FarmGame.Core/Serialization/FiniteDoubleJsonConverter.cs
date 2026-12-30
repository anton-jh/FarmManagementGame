using System.Text.Json;
using System.Text.Json.Serialization;

namespace FarmGame.Core.Serialization;

/// <summary>Reads and writes numbers so that they come back exactly the same, and refuses ones that are too large.</summary>
internal sealed class FiniteDoubleJsonConverter : JsonConverter<double>
{
    public override double Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Number && reader.TryGetDouble(out var value) && double.IsFinite(value) ? value : throw new JsonException("Expected a number.");

    public override void Write(Utf8JsonWriter writer, double value, JsonSerializerOptions options) => writer.WriteNumberValue(value);
}
