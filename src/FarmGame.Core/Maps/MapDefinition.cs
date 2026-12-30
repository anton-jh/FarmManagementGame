using System.Globalization;
using System.Text.Json;
using FarmGame.Core.Collections;
using FarmGame.Core.Files;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Maps;

/// <summary>The data file that describes a map (<c>map.json</c>): its imagery, scale and everything drawn on it.</summary>
public sealed record MapDefinition
{
    /// <summary>The map format this build reads and writes. Maps in any other format are refused.</summary>
    public const int CurrentFormatVersion = 1;

    public int FormatVersion { get; init; } = CurrentFormatVersion;

    public string Name { get; init; } = "";

    /// <summary>Path of the imagery file, relative to the definition file.</summary>
    public string Image { get; init; } = "";

    /// <summary>Ground size of one map pixel; null until the map's scale has been set. The real pixel size is still open (06, question 2).</summary>
    public double? MetresPerPixel { get; init; }

    public ValueList<Field> Fields { get; init; } = ValueList<Field>.Empty;
    public ValueList<RoadNode> RoadNodes { get; init; } = ValueList<RoadNode>.Empty;
    public ValueList<RoadSegment> RoadSegments { get; init; } = ValueList<RoadSegment>.Empty;
    public ValueList<Entrance> Entrances { get; init; } = ValueList<Entrance>.Empty;
    public ValueList<Boundary> Boundaries { get; init; } = ValueList<Boundary>.Empty;
    public ValueList<Farmyard> Farmyards { get; init; } = ValueList<Farmyard>.Empty;
    public ValueList<Wood> Woods { get; init; } = ValueList<Wood>.Empty;
    public ValueList<Watercourse> Watercourses { get; init; } = ValueList<Watercourse>.Empty;
    public ValueList<Building> Buildings { get; init; } = ValueList<Building>.Empty;

    /// <summary>The ground's heights; null for a flat map.</summary>
    public HeightSource? Heights { get; init; }

    public RoadNetwork Roads() => new(RoadNodes, RoadSegments);

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        AllowOutOfOrderMetadataProperties = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public static MapDefinition LoadFile(string path)
    {
        string json;
        try
        {
            json = File.ReadAllText(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new MapLoadException(path, "The file couldn't be read.", ex);
        }
        return Parse(json, path);
    }

    /// <summary>Reads and checks a definition. Problems that only make a map unplayable are left to <see cref="MapCheck"/>.</summary>
    /// <param name="sourcePath">Named in every error.</param>
    /// <exception cref="MapLoadException">The JSON is invalid or the definition is inconsistent.</exception>
    public static MapDefinition Parse(string json, string sourcePath)
    {
        MapDefinition definition;
        try
        {
            // The version comes first: a map in another format may not fit this one's shape at all.
            var probe = JsonSerializer.Deserialize<VersionProbe>(json, JsonOptions)
                        ?? throw new MapLoadException(sourcePath, "The file is empty.");
            switch (probe.FormatVersion)
            {
                case null:
                    throw new MapLoadException(sourcePath, "The map has no format version, so it was made by an older version of the game and can't be opened.");
                case var version and not CurrentFormatVersion:
                    throw new MapLoadException(sourcePath, $"The map is in format version {version}; this version of the game reads version {CurrentFormatVersion}.");
            }
            definition = JsonSerializer.Deserialize<MapDefinition>(json, JsonOptions)
                         ?? throw new MapLoadException(sourcePath, "The file is empty.");
        }
        catch (JsonException ex)
        {
            var where = ex.LineNumber is { } line ? $" (line {line + 1})" : "";
            throw new MapLoadException(sourcePath, $"The file isn't valid map JSON{where}.", ex);
        }

        if (definition.Validate() is { } error)
            throw new MapLoadException(sourcePath, error);
        return definition;
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    /// <summary>
    /// Writes the definition to a temporary file next to <paramref name="path"/>, then moves it into place, so a
    /// failed save never damages the file already there.
    /// </summary>
    /// <exception cref="InvalidOperationException">The definition isn't valid; that is a bug in the caller.</exception>
    /// <exception cref="IOException">The file couldn't be written.</exception>
    /// <exception cref="UnauthorizedAccessException">The file couldn't be written.</exception>
    public void SaveFile(string path)
    {
        if (Validate() is { } error) throw new InvalidOperationException($"Refusing to save an invalid map definition: {error}");
        AtomicFile.Write(path, temp => File.WriteAllText(temp, ToJson()));
    }

    /// <summary>The first thing that makes this definition unusable, in plain words; null if there is none.</summary>
    public string? Validate()
    {
        if (FormatVersion != CurrentFormatVersion)
            return $"The map is in format version {FormatVersion}; this version of the game reads version {CurrentFormatVersion}.";
        if (string.IsNullOrWhiteSpace(Name)) return "'name' is missing.";
        if (string.IsNullOrWhiteSpace(Image)) return "'image' is missing.";
        if (MetresPerPixel is { } mpp && (!(mpp > 0) || double.IsInfinity(mpp)))
            return $"'metresPerPixel' must be a positive number, got {mpp.ToString(Inv)}.";

        return CheckIds(Fields, f => f.Id)
               ?? CheckIds(RoadNodes, n => n.Id)
               ?? CheckIds(RoadSegments, s => s.Id)
               ?? CheckIds(Entrances, e => e.Id)
               ?? CheckIds(Boundaries, b => b.Id)
               ?? CheckIds(Farmyards, y => y.Id)
               ?? CheckIds(Woods, w => w.Id)
               ?? CheckIds(Watercourses, w => w.Id)
               ?? CheckIds(Buildings, b => b.Id)
               ?? ValidateFields()
               ?? ValidateRoads()
               ?? ValidateEntrances()
               ?? ValidateBoundaries()
               ?? ValidateFarmyards()
               ?? ValidateScenery()
               ?? ValidateHeights();
    }

    /// <summary>The first point outside a <paramref name="widthPx"/> × <paramref name="heightPx"/> image, in plain words; null if all are inside.</summary>
    public string? ValidateAgainstImage(int widthPx, int heightPx)
    {
        bool Outside(PixelPoint p) => p.X < 0 || p.Y < 0 || p.X > widthPx || p.Y > heightPx;
        string Message(object owner, PixelPoint p) => $"{Capitalise(owner)} has a point at {p}, outside the {widthPx}×{heightPx} image.";

        foreach (var field in Fields)
        foreach (var part in field.Parts)
        foreach (var ring in part.Islands.Prepend(part.Outer))
        foreach (var p in ring)
            if (Outside(p)) return Message(field.Id, p);
        foreach (var node in RoadNodes)
            if (Outside(node.Position)) return Message(node.Id, node.Position);
        foreach (var boundary in Boundaries)
        foreach (var p in boundary.Points)
            if (Outside(p)) return Message(boundary.Id, p);
        foreach (var farmyard in Farmyards)
        foreach (var p in farmyard.Outline)
            if (Outside(p)) return Message(farmyard.Id, p);
        foreach (var wood in Woods)
        foreach (var p in wood.Outline)
            if (Outside(p)) return Message(wood.Id, p);
        foreach (var watercourse in Watercourses)
        foreach (var p in watercourse.Points)
            if (Outside(p)) return Message(watercourse.Id, p);
        foreach (var building in Buildings)
        {
            var far = new PixelPoint(building.Corner.X + building.WidthPx, building.Corner.Y + building.DepthPx);
            if (Outside(building.Corner)) return Message(building.Id, building.Corner);
            if (Outside(far)) return Message(building.Id, far);
        }
        return null;
    }

    private static string? CheckIds<T, TId>(IEnumerable<T> items, Func<T, TId> id) where TId : struct, IMapId<TId>
    {
        var seen = new HashSet<int>();
        foreach (var item in items)
        {
            var value = id(item);
            if (value.Value <= 0) return $"{Capitalise(value)} has an invalid ID; IDs must be positive.";
            if (!seen.Add(value.Value)) return $"There are two of {value}.";
        }
        return null;
    }

    private string? ValidateFields()
    {
        foreach (var field in Fields)
        {
            if (string.IsNullOrWhiteSpace(field.Name)) return $"{Capitalise(field.Id)} has no name.";
            if (field.Parts.Count == 0) return $"{Capitalise(field.Id)} has no parts.";
            foreach (var part in field.Parts)
            {
                if (part.Outer.Count < 3) return $"{Capitalise(field.Id)} has a part with fewer than 3 corners.";
                if (part.Islands.Any(island => island.Count < 3)) return $"{Capitalise(field.Id)} has an island with fewer than 3 corners.";
            }
        }
        return null;
    }

    private string? ValidateRoads()
    {
        var nodes = RoadNodes.Select(n => n.Id).ToHashSet();
        foreach (var segment in RoadSegments)
        {
            if (!nodes.Contains(segment.From) || !nodes.Contains(segment.To))
                return $"{Capitalise(segment.Id)} refers to a road node that doesn't exist.";
            if (segment.From == segment.To) return $"{Capitalise(segment.Id)} starts and ends at the same node.";
        }
        return null;
    }

    private string? ValidateEntrances()
    {
        var fields = Fields.Select(f => f.Id).ToHashSet();
        var roads = Roads();
        foreach (var entrance in Entrances)
        {
            if (!fields.Contains(entrance.Field)) return $"{Capitalise(entrance.Id)} refers to a field that doesn't exist.";
            switch (entrance)
            {
                case PointEntrance point when !roads.HasNode(point.Node):
                    return $"{Capitalise(entrance.Id)} refers to a road node that doesn't exist.";
                case SectionEntrance section:
                    if (roads.ResolveChain(section.Segments) is null)
                        return $"{Capitalise(entrance.Id)} runs along road segments that don't exist or don't form one connected stretch.";
                    if (!(section.StartMetres >= 0) || !double.IsFinite(section.EndMetres) || !(section.EndMetres > section.StartMetres))
                        return $"{Capitalise(entrance.Id)} must end after it starts, got {section.StartMetres.ToString(Inv)} to {section.EndMetres.ToString(Inv)} m.";
                    break;
            }
        }
        return null;
    }

    private string? ValidateBoundaries()
    {
        foreach (var boundary in Boundaries)
            if (boundary.Points.Count < 2) return $"{Capitalise(boundary.Id)} has fewer than 2 points.";
        return null;
    }

    private string? ValidateFarmyards()
    {
        var nodes = RoadNodes.Select(n => n.Id).ToHashSet();
        foreach (var farmyard in Farmyards)
        {
            if (string.IsNullOrWhiteSpace(farmyard.Name)) return $"{Capitalise(farmyard.Id)} has no name.";
            if (!nodes.Contains(farmyard.Node)) return $"{Capitalise(farmyard.Id)} refers to a road node that doesn't exist.";
            if (farmyard.Outline.Count < 3) return $"{Capitalise(farmyard.Id)} has fewer than 3 corners.";
        }
        return null;
    }

    private string? ValidateScenery()
    {
        foreach (var wood in Woods)
            if (wood.Outline.Count < 3) return $"{Capitalise(wood.Id)} has fewer than 3 corners.";
        foreach (var watercourse in Watercourses)
        {
            if (watercourse.Points.Count < 2) return $"{Capitalise(watercourse.Id)} has fewer than 2 points.";
            if (!IsPositive(watercourse.WidthMetres)) return $"{Capitalise(watercourse.Id)} must have a positive width, got {watercourse.WidthMetres.ToString(Inv)} m.";
        }
        foreach (var building in Buildings)
        {
            if (building.WidthPx <= 0 || building.DepthPx <= 0) return $"{Capitalise(building.Id)} covers no ground.";
            if (!IsPositive(building.HeightMetres)) return $"{Capitalise(building.Id)} must have a positive height, got {building.HeightMetres.ToString(Inv)} m.";
        }
        return null;
    }

    private string? ValidateHeights()
    {
        if (Heights is not { } heights) return null;
        if (string.IsNullOrWhiteSpace(heights.File)) return "'heights.file' is missing.";
        if (heights.SpacingPx <= 0) return $"'heights.spacingPx' must be a positive number, got {heights.SpacingPx}.";
        if (!IsPositive(heights.MetresPerUnit)) return $"'heights.metresPerUnit' must be a positive number, got {heights.MetresPerUnit.ToString(Inv)}.";
        return double.IsFinite(heights.BaseMetres) ? null : "'heights.baseMetres' must be a number.";
    }

    private static bool IsPositive(double value) => value > 0 && double.IsFinite(value);

    /// <summary>Only the format version; missing when the map has none.</summary>
    private sealed record VersionProbe
    {
        public int? FormatVersion { get; init; }
    }

    private static string Capitalise(object value)
    {
        var text = value.ToString() ?? "";
        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }
}
