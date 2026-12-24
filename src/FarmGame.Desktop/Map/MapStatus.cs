using FarmGame.Core.Maps;

namespace FarmGame.Desktop.Map;

/// <summary>How a map's state reads in menus.</summary>
public static class MapStatus
{
    /// <summary>The status column: "Ready", "N problems", or why the map can't be read.</summary>
    public static (string Text, bool Warning) Of(MapListing listing) => listing switch
    {
        { Map: null } => (listing.LoadError ?? "", true),
        { Map.IsPlayable: true } => ("Ready", false),
        { Map: { } map } => (ProblemCount(map), true),
    };

    /// <summary>Why a map can't be played, in one line.</summary>
    public static string ProblemSummary(CheckedMap map) => map.Problems.Count switch
    {
        0 => "",
        1 => map.Problems[0].Message,
        var n => $"{map.Problems[0].Message} (and {n - 1} more)",
    };

    private static string ProblemCount(CheckedMap map) => map.Problems.Count == 1 ? "1 problem" : $"{map.Problems.Count} problems";
}
