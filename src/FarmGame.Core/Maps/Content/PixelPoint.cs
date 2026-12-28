using System.Text.Json;
using System.Text.Json.Serialization;

namespace FarmGame.Core.Maps.Content;

/// <summary>
/// A point on the corners of the map's pixel grid: (0, 0) is the top-left corner of the map and (width, height)
/// the bottom-right. Map geometry is stored on these integer corners so it converts to pixels exactly.
/// Serialised as <c>[x, y]</c>.
/// </summary>
[JsonConverter(typeof(PixelPointJsonConverter))]
public readonly record struct PixelPoint(int X, int Y)
{
    /// <summary>The point moved, but kept inside a <paramref name="widthPx"/> × <paramref name="heightPx"/> map.</summary>
    public PixelPoint MovedInside(int dx, int dy, int widthPx, int heightPx) => new(Math.Clamp(X + dx, 0, widthPx), Math.Clamp(Y + dy, 0, heightPx));

    public override string ToString() => $"({X}, {Y})";
}

internal sealed class PixelPointJsonConverter : JsonConverter<PixelPoint>
{
    public override PixelPoint Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.StartArray) throw new JsonException("A point must be [x, y].");
        reader.Read();
        var x = ReadInt32(ref reader, "A point's x");
        reader.Read();
        var y = ReadInt32(ref reader, "A point's y");
        reader.Read();
        if (reader.TokenType != JsonTokenType.EndArray) throw new JsonException("A point must be [x, y].");
        return new PixelPoint(x, y);
    }

    /// <summary>Reads a whole number, or throws a <see cref="JsonException"/> naming <paramref name="what"/>.</summary>
    internal static int ReadInt32(ref Utf8JsonReader reader, string what) =>
        reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var value)
            ? value
            : throw new JsonException($"{what} must be a whole number.");

    public override void Write(Utf8JsonWriter writer, PixelPoint value, JsonSerializerOptions options)
    {
        writer.WriteStartArray();
        writer.WriteNumberValue(value.X);
        writer.WriteNumberValue(value.Y);
        writer.WriteEndArray();
    }
}
