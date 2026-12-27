using System.Text.Json.Serialization;

namespace FarmGame.Core.Ground;

/// <summary>What is on a pixel's surface. A prototype stand-in until the soil and crop models exist (04a; 06, question 4).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<GroundCover>))]
public enum GroundCover : byte
{
    /// <summary>Not part of a field.</summary>
    [JsonStringEnumMemberName("unfarmed")] Unfarmed,
    [JsonStringEnumMemberName("stubble")] Stubble,
    [JsonStringEnumMemberName("cultivated")] Cultivated,
    [JsonStringEnumMemberName("drilled")] Drilled,
    [JsonStringEnumMemberName("youngCrop")] YoungCrop,
    [JsonStringEnumMemberName("ripeCrop")] RipeCrop,
}

public static class GroundCovers
{
    /// <summary>A crop tall enough to be ruined by driving through it.</summary>
    public static bool IsStandingCrop(this GroundCover cover) => cover is GroundCover.YoungCrop or GroundCover.RipeCrop;
}
