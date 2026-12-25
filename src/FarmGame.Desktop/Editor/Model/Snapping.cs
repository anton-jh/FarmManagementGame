using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>What a drawn point snapped to.</summary>
public enum SnapKind
{
    /// <summary>Nothing: the cursor rounded to the nearest pixel corner.</summary>
    None,

    /// <summary>A field corner, boundary point or road node.</summary>
    Point,

    /// <summary>The nearest point on a field edge, boundary or road, rounded to a pixel corner.</summary>
    Edge,
}

/// <param name="Node">The road node snapped to, or the road segment's when <see cref="Segment"/> is set.</param>
public sealed record Snap(PixelPoint Point, SnapKind Kind, Edge? Edge = null, RoadNodeId? Node = null, RoadSegmentId? Segment = null)
{
    /// <summary>Where a road point placed here goes.</summary>
    public RoadAnchor ToRoadAnchor() => (Node, Segment) switch
    {
        ({ } node, _) => new AtNode(node, Point),
        (_, { } segment) => new OnSegment(segment, Point),
        _ => new FreePoint(Point),
    };
}

/// <summary>Which things a tool snaps to.</summary>
[Flags]
public enum SnapTargets
{
    FieldCorners = 1,
    FieldEdges = 2,
    BoundaryPoints = 4,
    BoundaryEdges = 8,
    RoadNodes = 16,
    RoadSegments = 32,
    Roads = RoadNodes | RoadSegments,
    All = FieldCorners | FieldEdges | BoundaryPoints | BoundaryEdges | Roads,
}

/// <summary>Snaps drawn points to what is already on the map, so neighbouring things share exact corners and edges.</summary>
public static class Snapping
{
    /// <summary>
    /// The nearest point within <paramref name="tolerancePx"/> of (x, y), else the nearest edge, else the cursor;
    /// always a pixel corner inside the <paramref name="widthPx"/> × <paramref name="heightPx"/> map.
    /// </summary>
    /// <param name="ignore">A position never snapped to, such as the point being dragged.</param>
    public static Snap Find(MapDefinition map, RoadNetwork roads, double x, double y, double tolerancePx, SnapTargets targets, int widthPx, int heightPx, PixelPoint? ignore = null)
    {
        Snap? best = null;
        var bestDistance = tolerancePx;

        void ConsiderPoint(PixelPoint p, RoadNodeId? node)
        {
            if (p == ignore) return;
            var distance = Math.Sqrt((p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y));
            if (distance > bestDistance || (distance == bestDistance && best is not null)) return;
            bestDistance = distance;
            best = new Snap(p, SnapKind.Point, Node: node);
        }

        if (targets.HasFlag(SnapTargets.RoadNodes))
            foreach (var node in map.RoadNodes) ConsiderPoint(node.Position, node.Id);
        if (targets.HasFlag(SnapTargets.FieldCorners))
            foreach (var field in map.Fields)
            foreach (var part in field.Parts)
            foreach (var ring in part.Islands.Prepend(part.Outer))
            foreach (var p in ring) ConsiderPoint(p, null);
        if (targets.HasFlag(SnapTargets.BoundaryPoints))
            foreach (var boundary in map.Boundaries)
            foreach (var p in boundary.Points) ConsiderPoint(p, null);
        if (best is not null) return best;

        bestDistance = tolerancePx;
        void ConsiderEdge(PixelPoint a, PixelPoint b, RoadSegmentId? segment)
        {
            if (a == ignore || b == ignore) return;
            var (distance, nx, ny) = Picking.ToSegment(x, y, a, b);
            if (distance > bestDistance || (distance == bestDistance && best is not null)) return;
            bestDistance = distance;
            best = new Snap(Clamp((int)Math.Round(nx), (int)Math.Round(ny), widthPx, heightPx), SnapKind.Edge, new Edge(a, b), Segment: segment);
        }

        if (targets.HasFlag(SnapTargets.RoadSegments))
            foreach (var segment in roads.Segments) ConsiderEdge(roads.Node(segment.From).Position, roads.Node(segment.To).Position, segment.Id);
        if (targets.HasFlag(SnapTargets.FieldEdges))
            foreach (var field in map.Fields)
            foreach (var part in field.Parts)
            foreach (var ring in part.Islands.Prepend(part.Outer))
                for (var i = 0; i < ring.Count; i++) ConsiderEdge(ring[i], ring[(i + 1) % ring.Count], null);
        if (targets.HasFlag(SnapTargets.BoundaryEdges))
            foreach (var boundary in map.Boundaries)
                for (var i = 0; i + 1 < boundary.Points.Count; i++) ConsiderEdge(boundary.Points[i], boundary.Points[i + 1], null);

        return best ?? new Snap(Clamp((int)Math.Round(x), (int)Math.Round(y), widthPx, heightPx), SnapKind.None);
    }

    private static PixelPoint Clamp(int x, int y, int widthPx, int heightPx) => new(Math.Clamp(x, 0, widthPx), Math.Clamp(y, 0, heightPx));
}
