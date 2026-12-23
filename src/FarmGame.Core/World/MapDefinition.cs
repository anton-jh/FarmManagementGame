using System.Globalization;
using System.Text.Json;

namespace FarmGame.Core.World;

/// <summary>The data file that describes a map (<c>map.json</c>).</summary>
public sealed record MapDefinition
{
    public string Name { get; init; } = "";

    /// <summary>Path of the imagery file, relative to the definition file.</summary>
    public string Image { get; init; } = "";

    /// <summary>Ground size of one map pixel. The real pixel size is still open (06, question 2).</summary>
    public double MetresPerPixel { get; init; } = 1.0;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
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

    /// <param name="sourcePath">Named in every error.</param>
    public static MapDefinition Parse(string json, string sourcePath)
    {
        MapDefinition? definition;
        try
        {
            definition = JsonSerializer.Deserialize<MapDefinition>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            var where = ex.LineNumber is { } line ? $" (line {line + 1})" : "";
            throw new MapLoadException(sourcePath, $"The file isn't valid map JSON{where}.", ex);
        }

        if (definition is null)
            throw new MapLoadException(sourcePath, "The file is empty.");
        if (string.IsNullOrWhiteSpace(definition.Name))
            throw new MapLoadException(sourcePath, "'name' is missing.");
        if (string.IsNullOrWhiteSpace(definition.Image))
            throw new MapLoadException(sourcePath, "'image' is missing.");
        if (!(definition.MetresPerPixel > 0) || double.IsInfinity(definition.MetresPerPixel))
            throw new MapLoadException(sourcePath,
                $"'metresPerPixel' must be a positive number, got {definition.MetresPerPixel.ToString(CultureInfo.InvariantCulture)}.");

        return definition;
    }

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}
