using FarmGame.Core.Collections;

namespace FarmGame.Core.Maps.Content;

/// <summary>Lookups over a map's road nodes and segments. Assumes IDs are unique and references resolve (checked at load).</summary>
public sealed class RoadNetwork
{
    private readonly Dictionary<RoadNodeId, RoadNode> _nodes;
    private readonly Dictionary<RoadSegmentId, RoadSegment> _segments;
    private readonly Dictionary<RoadNodeId, List<RoadSegment>> _segmentsAtNode = [];

    public RoadNetwork(IEnumerable<RoadNode> nodes, IEnumerable<RoadSegment> segments)
    {
        _nodes = nodes.ToDictionary(n => n.Id);
        _segments = segments.ToDictionary(s => s.Id);
        // Sorted by ID so every walk over the network is in a fixed order.
        foreach (var segment in _segments.Values.OrderBy(s => s.Id.Value))
        {
            SegmentsAt(segment.From).Add(segment);
            SegmentsAt(segment.To).Add(segment);
        }
    }

    public RoadNode Node(RoadNodeId id) => _nodes[id];

    public RoadSegment Segment(RoadSegmentId id) => _segments[id];

    public bool HasNode(RoadNodeId id) => _nodes.ContainsKey(id);

    /// <summary>Segments that start or end at the node, in ID order.</summary>
    public IReadOnlyList<RoadSegment> SegmentsAtNode(RoadNodeId id) => _segmentsAtNode.TryGetValue(id, out var list) ? list : [];

    public IEnumerable<RoadSegment> Segments => _segments.Values.OrderBy(s => s.Id.Value);

    /// <summary>Every node with a way along the roads to one of <paramref name="starts"/>, those included.</summary>
    public HashSet<RoadNodeId> NodesConnectedTo(IEnumerable<RoadNodeId> starts)
    {
        var reached = new HashSet<RoadNodeId>();
        var queue = new Queue<RoadNodeId>();
        foreach (var start in starts)
            if (reached.Add(start)) queue.Enqueue(start);
        while (queue.TryDequeue(out var node))
        {
            foreach (var segment in SegmentsAtNode(node))
            {
                var other = segment.From == node ? segment.To : segment.From;
                if (reached.Add(other)) queue.Enqueue(other);
            }
        }
        return reached;
    }

    /// <summary>
    /// The nodes along a chain of segments, from the chain's start (see <see cref="SectionEntrance"/>), or null if
    /// the segments don't exist or don't form one unbranched path that visits no node twice.
    /// </summary>
    public IReadOnlyList<RoadNodeId>? ResolveChain(ValueList<RoadSegmentId> chain)
    {
        if (chain.Count == 0 || chain.Any(id => !_segments.ContainsKey(id))) return null;

        var first = _segments[chain[0]];
        RoadNodeId start;
        if (chain.Count == 1) start = first.From;
        else
        {
            var second = _segments[chain[1]];
            if (first.To == second.From || first.To == second.To) start = first.From;
            else if (first.From == second.From || first.From == second.To) start = first.To;
            else return null;
        }

        var nodes = new List<RoadNodeId> { start };
        var visited = new HashSet<RoadNodeId> { start };
        var at = start;
        foreach (var id in chain)
        {
            var segment = _segments[id];
            RoadNodeId next;
            if (segment.From == at) next = segment.To;
            else if (segment.To == at) next = segment.From;
            else return null;
            if (!visited.Add(next)) return null;
            nodes.Add(next);
            at = next;
        }
        return nodes;
    }

    private List<RoadSegment> SegmentsAt(RoadNodeId id)
    {
        if (!_segmentsAtNode.TryGetValue(id, out var list)) _segmentsAtNode[id] = list = [];
        return list;
    }
}
