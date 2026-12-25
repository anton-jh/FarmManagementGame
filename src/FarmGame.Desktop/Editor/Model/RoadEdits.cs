using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>Where a road point goes: onto a node that exists, onto a segment (which is split there), or a new node.</summary>
public abstract record RoadAnchor(PixelPoint Position);

public sealed record AtNode(RoadNodeId Node, PixelPoint Position) : RoadAnchor(Position);

public sealed record OnSegment(RoadSegmentId Segment, PixelPoint Position) : RoadAnchor(Position);

public sealed record FreePoint(PixelPoint Position) : RoadAnchor(Position);

/// <summary>Edits on the road network. Entrances along a split segment are kept on the same stretch of road.</summary>
public static class RoadEdits
{
    /// <summary>The node for the anchor, adding it (and splitting a segment) if needed.</summary>
    public static (MapDefinition Map, RoadNodeId Node) Place(MapDefinition map, RoadAnchor anchor) => anchor switch
    {
        AtNode at => (map, at.Node),
        OnSegment on => SplitSegment(map, on.Segment, on.Position),
        FreePoint free => AddNode(map, free.Position),
        _ => throw new ArgumentException($"Unknown anchor {anchor.GetType().Name}.", nameof(anchor)),
    };

    /// <summary>
    /// A road through the anchors in order, joined to the nodes and segments they snapped to. A point snapped to a
    /// segment that an earlier point of the same road has split goes onto whichever piece it lies on now.
    /// </summary>
    public static EditResult AddRoad(MapDefinition map, IReadOnlyList<RoadAnchor> anchors, double widthMetres)
    {
        if (!(widthMetres > 0) || !double.IsFinite(widthMetres)) return EditResult.Refused("A road's width must be more than 0 m.");
        RoadNodeId? previous = null;
        var added = new List<MapItem>();
        foreach (var anchor in anchors)
        {
            var (next, node) = Place(map, Reresolve(map, anchor));
            map = previous is { } from ? Connect(next, from, node, widthMetres) : next;
            if (map.RoadSegments.Count > next.RoadSegments.Count) added.Add(new RoadSegmentItem(map.RoadSegments[^1].Id));
            previous = node;
        }
        return added.Count == 0 ? EditResult.Refused("Draw the road over at least two different points.") : EditResult.Done(map, added);
    }

    /// <summary>Adds a segment between two nodes, unless they are the same node or already joined.</summary>
    public static MapDefinition Connect(MapDefinition map, RoadNodeId a, RoadNodeId b, double widthMetres)
    {
        if (a == b || map.RoadSegments.Any(s => (s.From == a && s.To == b) || (s.From == b && s.To == a))) return map;
        var id = NextId.After(map.RoadSegments, s => s.Id);
        return map with { RoadSegments = map.RoadSegments.Add(new RoadSegment(id, a, b, widthMetres)) };
    }

    /// <summary>
    /// Puts a node on the segment at <paramref name="position"/>: the segment keeps its ID up to the new node and a
    /// new segment carries on to its old end. A position on one of its ends gives that end's node.
    /// </summary>
    public static (MapDefinition Map, RoadNodeId Node) SplitSegment(MapDefinition map, RoadSegmentId id, PixelPoint position)
    {
        var roads = map.Roads();
        var segment = roads.Segment(id);
        if (roads.Node(segment.From).Position == position) return (map, segment.From);
        if (roads.Node(segment.To).Position == position) return (map, segment.To);

        var (withNode, node) = AddNode(map, position);
        var rest = new RoadSegment(NextId.After(map.RoadSegments, s => s.Id), node, segment.To, segment.WidthMetres);
        var index = IndexOf(map.RoadSegments, s => s.Id == id);
        var entrances = map.Entrances.Select(e => e is SectionEntrance section && section.Segments.Contains(id)
            ? section with { Segments = SplitInChain(roads, section.Segments, id, segment.From, rest.Id) }
            : e).ToValueList();
        return (withNode with
        {
            RoadSegments = map.RoadSegments.SetItem(index, segment with { To = node }).Add(rest),
            Entrances = entrances,
        }, node);
    }

    public static MapDefinition MoveNode(MapDefinition map, RoadNodeId id, PixelPoint position)
    {
        var index = IndexOf(map.RoadNodes, n => n.Id == id);
        return map with { RoadNodes = map.RoadNodes.SetItem(index, map.RoadNodes[index] with { Position = position }) };
    }

    /// <summary>
    /// Makes <paramref name="from"/> part of <paramref name="into"/>: its segments, entrances and farmyards move
    /// over. Segments that would join a node to itself or repeat another segment go, with entrances along them.
    /// </summary>
    public static MapDefinition MergeNodes(MapDefinition map, RoadNodeId from, RoadNodeId into)
    {
        if (from == into) return map;
        RoadNodeId Map(RoadNodeId n) => n == from ? into : n;

        var segments = new List<RoadSegment>();
        foreach (var segment in map.RoadSegments)
        {
            var moved = segment with { From = Map(segment.From), To = Map(segment.To) };
            if (moved.From == moved.To) continue;
            if (segments.Any(s => (s.From == moved.From && s.To == moved.To) || (s.From == moved.To && s.To == moved.From))) continue;
            segments.Add(moved);
        }
        return MapCleanup.RemoveDangling(map with
        {
            RoadNodes = map.RoadNodes.Where(n => n.Id != from).ToValueList(),
            RoadSegments = segments.ToValueList(),
            Farmyards = map.Farmyards.Select(y => y with { Node = Map(y.Node) }).ToValueList(),
            Entrances = map.Entrances.Select(e => e is PointEntrance p ? p with { Node = Map(p.Node) } : e).ToValueList(),
        });
    }

    /// <summary>Deletes the nodes and segments, and whatever needed them.</summary>
    public static MapDefinition Delete(MapDefinition map, IReadOnlyCollection<RoadNodeId> nodes, IReadOnlyCollection<RoadSegmentId> segments) =>
        MapCleanup.RemoveDangling(map with
        {
            RoadNodes = map.RoadNodes.Where(n => !nodes.Contains(n.Id)).ToValueList(),
            RoadSegments = map.RoadSegments.Where(s => !segments.Contains(s.Id)).ToValueList(),
        });

    public static EditResult SetWidth(MapDefinition map, IReadOnlyCollection<RoadSegmentId> ids, double widthMetres)
    {
        if (!(widthMetres > 0) || !double.IsFinite(widthMetres)) return EditResult.Refused("A road's width must be more than 0 m.");
        var segments = map.RoadSegments.Select(s => ids.Contains(s.Id) ? s with { WidthMetres = widthMetres } : s).ToValueList();
        return EditResult.Done(map with { RoadSegments = segments }, ids.Select(id => (MapItem)new RoadSegmentItem(id)).ToList());
    }

    /// <summary>
    /// Fits an anchor taken from an earlier version of the map to this one: a free point on a node joins it, and a
    /// segment anchor whose segment no longer runs through its point moves to the segment that does, or is left free.
    /// </summary>
    private static RoadAnchor Reresolve(MapDefinition map, RoadAnchor anchor)
    {
        if (anchor is FreePoint free)
            return map.RoadNodes.FirstOrDefault(n => n.Position == free.Position) is { } existing ? new AtNode(existing.Id, free.Position) : free;
        if (anchor is not OnSegment on) return anchor;
        var roads = map.Roads();
        var best = roads.Segments
            .Select(s => (s.Id, Picking.ToSegment(on.Position.X, on.Position.Y, roads.Node(s.From).Position, roads.Node(s.To).Position).Distance))
            .Where(s => s.Distance <= OnSegmentTolerancePx)
            .OrderBy(s => s.Distance).ThenBy(s => s.Id.Value)
            .Select(s => (RoadSegmentId?)s.Id)
            .FirstOrDefault();
        return best is { } id ? on with { Segment = id } : new FreePoint(on.Position);
    }

    /// <summary>A snapped point is rounded to a pixel corner, so it may lie this far off the segment it snapped to.</summary>
    private const double OnSegmentTolerancePx = 1.5;

    private static (MapDefinition Map, RoadNodeId Node) AddNode(MapDefinition map, PixelPoint position)
    {
        var id = NextId.After(map.RoadNodes, n => n.Id);
        return (map with { RoadNodes = map.RoadNodes.Add(new RoadNode(id, position)) }, id);
    }

    /// <summary>The chain with <paramref name="split"/> followed or preceded by <paramref name="rest"/>, in the direction the chain runs.</summary>
    private static ValueList<RoadSegmentId> SplitInChain(RoadNetwork roads, ValueList<RoadSegmentId> chain, RoadSegmentId split, RoadNodeId splitFrom, RoadSegmentId rest)
    {
        var nodes = roads.ResolveChain(chain) ?? throw new InvalidOperationException("A section entrance's road doesn't form a chain.");
        var result = new List<RoadSegmentId>();
        for (var i = 0; i < chain.Count; i++)
        {
            if (chain[i] != split)
            {
                result.Add(chain[i]);
                continue;
            }
            // The chain runs along the split segment from nodes[i] to nodes[i + 1].
            if (nodes[i] == splitFrom) result.AddRange([split, rest]);
            else result.AddRange([rest, split]);
        }
        return result.ToValueList();
    }

    private static int IndexOf<T>(ValueList<T> items, Func<T, bool> match)
    {
        for (var i = 0; i < items.Count; i++)
            if (match(items[i])) return i;
        throw new ArgumentException("The item isn't on the map.");
    }
}
