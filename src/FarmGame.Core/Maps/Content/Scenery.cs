using System.Text.Json.Serialization;
using FarmGame.Core.Collections;

namespace FarmGame.Core.Maps.Content;

/// <summary>An area covered by trees.</summary>
/// <param name="Outline">A closed ring of at least 3 corners.</param>
public sealed record Wood(WoodId Id, ValueList<PixelPoint> Outline);

/// <summary>A river or stream along a centre line.</summary>
/// <param name="Points">An open line of at least 2 points.</param>
public sealed record Watercourse(WatercourseId Id, ValueList<PixelPoint> Points, double WidthMetres);

[JsonConverter(typeof(JsonStringEnumConverter<BuildingKind>))]
public enum BuildingKind
{
    [JsonStringEnumMemberName("barn")] Barn,
    [JsonStringEnumMemberName("silo")] Silo,
}

/// <summary>A building on a rectangle of map pixels, from <paramref name="Corner"/> (its top-left on the map).</summary>
/// <param name="HeightMetres">From the ground to the eaves.</param>
public sealed record Building(BuildingId Id, BuildingKind Kind, PixelPoint Corner, int WidthPx, int DepthPx, double HeightMetres);
