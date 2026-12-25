using FarmGame.Core.Maps;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>The outcome of an edit: the new map and what to select, or why the edit can't be made.</summary>
public abstract record EditResult
{
    public static EditResult Done(MapDefinition map, params IReadOnlyList<MapItem> select) => new Applied(map, select);

    public static EditResult Refused(string reason) => new Refusal(reason);
}

/// <param name="Select">What the editor selects afterwards; empty keeps nothing selected.</param>
public sealed record Applied(MapDefinition Map, IReadOnlyList<MapItem> Select) : EditResult;

/// <param name="Reason">Plain words for the player.</param>
public sealed record Refusal(string Reason) : EditResult;
