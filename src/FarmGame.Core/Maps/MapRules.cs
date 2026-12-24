using System.Globalization;
using System.Text.Json;

namespace FarmGame.Core.Maps;

/// <summary>Tuning values for what makes a map playable, from <c>data/map-rules.json</c>.</summary>
public sealed record MapRules
{
    /// <summary>
    /// How far a road's edge may be from a field's edge for an entrance between them, in metres.
    /// A tuning starting point, not a measured value.
    /// </summary>
    public required double EntranceMaxGapMetres { get; init; }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <exception cref="InvalidDataException">The file is missing or invalid; the message names the file and the value.</exception>
    public static MapRules LoadFile(string path)
    {
        MapRules? rules;
        try
        {
            rules = JsonSerializer.Deserialize<MapRules>(File.ReadAllText(path), JsonOptions);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new InvalidDataException($"{path}: the map rules couldn't be read. {ex.Message}", ex);
        }

        if (rules is null) throw new InvalidDataException($"{path}: the file is empty.");
        if (!(rules.EntranceMaxGapMetres >= 0) || double.IsInfinity(rules.EntranceMaxGapMetres))
            throw new InvalidDataException(string.Create(CultureInfo.InvariantCulture,
                $"{path}: 'entranceMaxGapMetres' must be zero or more, got {rules.EntranceMaxGapMetres}."));
        return rules;
    }
}
