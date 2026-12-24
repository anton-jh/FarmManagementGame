using FarmGame.Core.World;

namespace FarmGame.Core.Maps;

/// <summary>A map that has been read and checked: its fields' pixels and anything that stops it from being played.</summary>
public sealed class CheckedMap
{
    private CheckedMap(MapHeader header, FieldLayer fields, IReadOnlyList<MapProblem> problems)
    {
        Header = header;
        Fields = fields;
        Problems = problems;
    }

    public static CheckedMap Check(MapHeader header, MapRules rules)
    {
        var fields = new FieldLayer(header.Definition.Fields, header.WidthPx, header.HeightPx);
        return new CheckedMap(header, fields, MapCheck.Run(header.Definition, fields, header.WidthPx, header.HeightPx, rules));
    }

    public MapHeader Header { get; }

    public MapDefinition Definition => Header.Definition;

    public FieldLayer Fields { get; }

    public IReadOnlyList<MapProblem> Problems { get; }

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
