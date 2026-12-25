using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>A stretch of road: a chain of segments and how far along it, in pixels, the stretch starts and ends.</summary>
public sealed record RoadStretch(ValueList<RoadSegmentId> Segments, double StartPx, double EndPx);

/// <summary>Edits on field entrances.</summary>
public static class EntranceEdits
{
    public static EditResult AddPoint(MapDefinition map, FieldId field, RoadNodeId node)
    {
        if (map.Entrances.OfType<PointEntrance>().Any(e => e.Field == field && e.Node == node))
            return EditResult.Refused("That entrance is already there.");
        var id = NextId.After(map.Entrances, e => e.Id);
        return EditResult.Done(map with { Entrances = map.Entrances.Add(new PointEntrance(id, field, node)) }, new EntranceItem(id));
    }

    public static EditResult AddSection(MapDefinition map, FieldId field, RoadStretch stretch, double metresPerPixel)
    {
        var id = NextId.After(map.Entrances, e => e.Id);
        var entrance = new SectionEntrance(id, field, stretch.Segments, stretch.StartPx * metresPerPixel, stretch.EndPx * metresPerPixel);
        return EditResult.Done(map with { Entrances = map.Entrances.Add(entrance) }, new EntranceItem(id));
    }

    public static MapDefinition Delete(MapDefinition map, IReadOnlyCollection<EntranceId> ids) =>
        MapCleanup.RemoveDangling(map with { Entrances = map.Entrances.Where(e => !ids.Contains(e.Id)).ToValueList() });

    /// <summary>
    /// The stretch of road from point <paramref name="from"/> on segment <paramref name="fromSegment"/> to point
    /// <paramref name="to"/> on <paramref name="toSegment"/>, by the route with the fewest segments; null if the
    /// segments aren't connected or the route would pass a node twice.
    /// </summary>
    public static RoadStretch? FindStretch(RoadNetwork roads, RoadSegmentId fromSegment, PixelPoint from, RoadSegmentId toSegment, PixelPoint to)
    {
        if (fromSegment == toSegment)
        {
            var segment = roads.Segment(fromSegment);
            var start = roads.Node(segment.From).Position;
            var (a, b) = (Distance(start, from), Distance(start, to));
            return new RoadStretch([fromSegment], Math.Min(a, b), Math.Max(a, b));
        }

        RoadStretch? best = null;
        var first = roads.Segment(fromSegment);
        var last = roads.Segment(toSegment);
        foreach (var leave in new[] { first.From, first.To })
        {
            if (Route(roads, leave, last, fromSegment, toSegment) is not var (between, arrive)) continue;
            var chain = new List<RoadSegmentId> { fromSegment };
            chain.AddRange(between);
            chain.Add(toSegment);
            if (best is not null && chain.Count >= best.Segments.Count) continue;
            var ids = chain.ToValueList();
            if (roads.ResolveChain(ids) is not { } nodes) continue;

            var lengthToLast = 0.0;
            for (var i = 0; i + 2 < nodes.Count; i++) lengthToLast += Distance(roads.Node(nodes[i]).Position, roads.Node(nodes[i + 1]).Position);
            var startPx = Distance(roads.Node(nodes[0]).Position, from);
            var endPx = lengthToLast + Distance(roads.Node(arrive).Position, to);
            best = new RoadStretch(ids, startPx, endPx);
        }
        return best;
    }

    /// <summary>The fewest segments from <paramref name="start"/> to either end of <paramref name="target"/>, not using the two end segments.</summary>
    private static (List<RoadSegmentId> Between, RoadNodeId Arrive)? Route(RoadNetwork roads, RoadNodeId start, RoadSegment target, RoadSegmentId skip1, RoadSegmentId skip2)
    {
        var cameBy = new Dictionary<RoadNodeId, (RoadNodeId From, RoadSegmentId Segment)>();
        var queue = new Queue<RoadNodeId>();
        var seen = new HashSet<RoadNodeId> { start };
        queue.Enqueue(start);
        while (queue.TryDequeue(out var node))
        {
            if (node == target.From || node == target.To)
            {
                var between = new List<RoadSegmentId>();
                for (var at = node; at != start; at = cameBy[at].From) between.Add(cameBy[at].Segment);
                between.Reverse();
                return (between, node);
            }
            foreach (var segment in roads.SegmentsAtNode(node))
            {
                if (segment.Id == skip1 || segment.Id == skip2) continue;
                var next = segment.From == node ? segment.To : segment.From;
                if (!seen.Add(next)) continue;
                cameBy[next] = (node, segment.Id);
                queue.Enqueue(next);
            }
        }
        return null;
    }

    private static double Distance(PixelPoint a, PixelPoint b)
    {
        double dx = a.X - b.X, dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }
}
