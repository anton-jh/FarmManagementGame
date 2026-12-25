using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;
using FarmGame.Desktop.Editor.Model;

namespace FarmGame.Tests.Editor;

/// <summary>Helpers for editor model tests on a 200 × 200 map.</summary>
public static class EditorTestMaps
{
    public const int Size = 200;

    public static MapDefinition MapOf(params Field[] fields) => new() { Name = "Edit", Image = "map.png", MetresPerPixel = 1, Fields = fields.ToValueList() };

    public static FieldLayer Layer(MapDefinition map) => new(map.Fields, Size, Size);

    public static IReadOnlyList<PixelPoint> Points(params (int X, int Y)[] points) => points.Select(p => new PixelPoint(p.X, p.Y)).ToList();

    public static MapDefinition Applied(EditResult result) => Assert.IsType<Applied>(result).Map;

    public static PixelSpans PixelsOf(MapDefinition map, int field) =>
        Layer(map).Fields.Single(f => f.Field.Id == new FieldId(field)).Pixels;

    /// <summary>The map is valid and no two of its fields share a pixel.</summary>
    public static void AssertSound(MapDefinition map)
    {
        Assert.Null(map.Validate());
        Assert.Null(map.ValidateAgainstImage(Size, Size));
        var fields = Layer(map).Fields;
        for (var i = 0; i < fields.Count; i++)
        for (var j = i + 1; j < fields.Count; j++)
            Assert.True(fields[i].Pixels.Intersect(fields[j].Pixels).IsEmpty, $"Fields {fields[i].Field.Id} and {fields[j].Field.Id} overlap.");
    }
}
