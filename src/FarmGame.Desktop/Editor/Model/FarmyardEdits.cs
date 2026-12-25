using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>Edits on farmyards. A farmyard sits on a road node and moves with it.</summary>
public static class FarmyardEdits
{
    public static EditResult Add(MapDefinition map, RoadNodeId node)
    {
        if (map.Farmyards.Any(y => y.Node == node)) return EditResult.Refused("There is a farmyard here already.");
        var id = NextId.After(map.Farmyards, y => y.Id);
        return EditResult.Done(map with { Farmyards = map.Farmyards.Add(new Farmyard(id, $"Farmyard {id.Value}", node)) }, new FarmyardItem(id));
    }

    public static EditResult Rename(MapDefinition map, FarmyardId id, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return EditResult.Refused("A farmyard needs a name.");
        var farmyards = map.Farmyards.Select(y => y.Id == id ? y with { Name = name.Trim() } : y).ToValueList();
        return EditResult.Done(map with { Farmyards = farmyards }, new FarmyardItem(id));
    }

    public static MapDefinition Delete(MapDefinition map, IReadOnlyCollection<FarmyardId> ids) =>
        MapCleanup.RemoveDangling(map with { Farmyards = map.Farmyards.Where(y => !ids.Contains(y.Id)).ToValueList() });
}
