using FarmGame.Core.Maps.Geometry;
using FarmGame.Core.World;

namespace FarmGame.Core.Maps;

/// <summary>A map that has been read and checked: its fields' pixels and anything that stops it from being played.</summary>
public sealed class CheckedMap
{
    private CheckedMap(MapHeader header, FieldLayer fields, MapCheckResult check)
    {
        Header = header;
        Fields = fields;
        var roads = Definition.Roads();
        Farmyards = Definition.Farmyards.Select(y => new FarmyardArea(y, roads, header.WidthPx, header.HeightPx)).ToArray();
        Problems = check.Problems;
        Unreachable = check.Unreachable;
    }

    public static CheckedMap Check(MapHeader header) =>
        Check(header, new FieldLayer(header.Definition.Fields, header.WidthPx, header.HeightPx));

    /// <param name="fields">The definition's fields, already worked out for the header's image size.</param>
    public static CheckedMap Check(MapHeader header, FieldLayer fields)
    {
        if (fields.WidthPx != header.WidthPx || fields.HeightPx != header.HeightPx)
            throw new ArgumentException("The fields were worked out for another image size.", nameof(fields));
        return new CheckedMap(header, fields, MapCheck.Run(header.Definition, fields));
    }

    public MapHeader Header { get; }

    public MapDefinition Definition => Header.Definition;

    public FieldLayer Fields { get; }

    /// <summary>In the map file's order.</summary>
    public IReadOnlyList<FarmyardArea> Farmyards { get; }

    public IReadOnlyList<MapProblem> Problems { get; }

    /// <summary>Field pixels a vehicle can't reach from a farmyard.</summary>
    public PixelSpans Unreachable { get; }

    /// <summary>A map with problems can be edited and saved, but not played.</summary>
    public bool IsPlayable => Problems.Count == 0;

    /// <summary>The world to play on this map.</summary>
    /// <exception cref="InvalidOperationException">The map isn't playable.</exception>
    public WorldMap ToWorld()
    {
        if (!IsPlayable || Definition.MetresPerPixel is not { } metresPerPixel)
            throw new InvalidOperationException($"Map '{Definition.Name}' has problems and can't be played.");
        return new WorldMap(Definition.Name, Header.WidthPx, Header.HeightPx, metresPerPixel);
    }
}
