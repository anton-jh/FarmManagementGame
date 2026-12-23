using System.Text.Json;
using System.Text.Json.Serialization;

namespace FarmGame.Core.World;

/// <summary>
/// The data file that describes a map (<c>map.json</c>). Simulation parameters live in data, not code
/// (01-architecture), so everything about a map that isn't the image itself goes here.
/// </summary>
public sealed record MapDefinition
{
    /// <summary>Display name of the map.</summary>
    public required string Name { get; init; }

    /// <summary>Path of the imagery file, relative to the definition file.</summary>
    public required string Image { get; init; }

    /// <summary>
    /// Ground size of one map pixel, in metres. All spatial state is per pixel (02-world-and-map);
    /// the real pixel size is still open (06, question 2), so it is configurable per map.
    /// </summary>
    public double MetresPerPixel { get; init; } = 1.0;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public static MapDefinition Parse(string json)
    {
        var definition = JsonSerializer.Deserialize<MapDefinition>(json, JsonOptions)
                         ?? throw new InvalidDataException("Map definition is empty.");
        definition.Validate();
        return definition;
    }

    public static MapDefinition LoadFile(string path) => Parse(File.ReadAllText(path));

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    private void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name))
            throw new InvalidDataException("Map definition needs a 'name'.");
        if (string.IsNullOrWhiteSpace(Image))
            throw new InvalidDataException("Map definition needs an 'image'.");
        if (!(MetresPerPixel > 0) || double.IsInfinity(MetresPerPixel))
            throw new InvalidDataException($"'metresPerPixel' must be a positive number, got {MetresPerPixel}.");
    }
}
