using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Editing;

/// <summary>Edits on farmyards. A farmyard sits on a road node and moves with it.</summary>
public static class FarmyardEdits
{
    /// <summary>How far a new farmyard reaches from its node.</summary>
    private const int NewReachPx = 50;

    /// <summary>A square around the node, kept inside a <paramref name="widthPx"/> × <paramref name="heightPx"/> map.</summary>
    public static EditResult Add(MapDefinition map, RoadNodeId node, int widthPx, int heightPx)
    {
        if (map.Farmyards.Any(y => y.Node == node)) return EditResult.Refused("There is a farmyard here already.");
        var id = NextId.After(map.Farmyards, y => y.Id);
        var at = map.Roads().Node(node).Position;
        var outline = new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }.Select(c => at.MovedInside(c.Item1 * NewReachPx, c.Item2 * NewReachPx, widthPx, heightPx)).ToValueList();
        return EditResult.Done(map with { Farmyards = map.Farmyards.Add(new Farmyard(id, $"Farmyard {id.Value}", node, outline)) }, new FarmyardItem(id));
    }

    public static EditResult Rename(MapDefinition map, FarmyardId id, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return EditResult.Refused("A farmyard needs a name.");
        var farmyards = map.Farmyards.Select(y => y.Id == id ? y with { Name = name.Trim() } : y).ToValueList();
        return EditResult.Done(map with { Farmyards = farmyards }, new FarmyardItem(id));
    }

    /// <summary>Moves the outlines of the farmyards on a node with it, kept inside the map.</summary>
    internal static MapDefinition MoveOutlines(MapDefinition map, RoadNodeId node, int dx, int dy, int widthPx, int heightPx) => map with
    {
        Farmyards = map.Farmyards.Select(y => y.Node == node ? y with { Outline = y.Outline.Select(p => p.MovedInside(dx, dy, widthPx, heightPx)).ToValueList() } : y).ToValueList(),
    };

    public static MapDefinition Delete(MapDefinition map, IReadOnlyCollection<FarmyardId> ids) =>
        MapCleanup.RemoveDangling(map with { Farmyards = map.Farmyards.Where(y => !ids.Contains(y.Id)).ToValueList() });
}
