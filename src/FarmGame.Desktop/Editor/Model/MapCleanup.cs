using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>Removes what an edit has left pointing at nothing, so every edit ends in a valid map.</summary>
public static class MapCleanup
{
    /// <summary>
    /// Drops road segments whose nodes are gone, entrances whose field, node or road is gone, farmyards whose node
    /// is gone, and road nodes nothing uses any more.
    /// </summary>
    public static MapDefinition RemoveDangling(MapDefinition map)
    {
        var nodes = map.RoadNodes.Select(n => n.Id).ToHashSet();
        var segments = map.RoadSegments.Where(s => nodes.Contains(s.From) && nodes.Contains(s.To)).ToValueList();
        var farmyards = map.Farmyards.Where(y => nodes.Contains(y.Node)).ToValueList();
        var fields = map.Fields.Select(f => f.Id).ToHashSet();
        var roads = new RoadNetwork(map.RoadNodes, segments);
        var entrances = map.Entrances.Where(e => fields.Contains(e.Field) && e switch
        {
            PointEntrance point => nodes.Contains(point.Node),
            SectionEntrance section => roads.ResolveChain(section.Segments) is not null,
            _ => throw new InvalidOperationException($"Unknown entrance type {e.GetType().Name}."),
        }).ToValueList();

        var used = segments.SelectMany(s => new[] { s.From, s.To })
            .Concat(farmyards.Select(y => y.Node))
            .Concat(entrances.OfType<PointEntrance>().Select(e => e.Node))
            .ToHashSet();
        return map with
        {
            RoadNodes = map.RoadNodes.Where(n => used.Contains(n.Id)).ToValueList(),
            RoadSegments = segments,
            Farmyards = farmyards,
            Entrances = entrances,
        };
    }
}
