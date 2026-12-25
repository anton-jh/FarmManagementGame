using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Desktop.Editor.Model;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Editor.Tools;

/// <summary>
/// V: click to select, Shift+click to add or take away. Drag a corner, boundary point or road junction to move
/// it; corners in the same place move together unless Alt is held. Drag an edge or a road to add a corner or
/// junction there and move it. A junction dropped on another junction joins them.
/// </summary>
public sealed class SelectTool : IEditorTool
{
    private Hit? _hover;
    private Vector2 _hoverAt = new(float.NaN);
    private MapDefinition? _hoverMap;
    private double _hoverTolerancePx;

    private bool _pressed;
    private Hit? _pressHit;
    private Vector2 _pressWorld;
    private Drag? _drag;

    /// <summary>A drag in progress, from the map it started on (with any corner or junction added for it).</summary>
    private sealed class Drag(MapDefinition start, PixelPoint origin, IReadOnlyList<MapItem> points, RoadNodeId? node)
    {
        public MapDefinition Start { get; } = start;
        public PixelPoint Origin { get; } = origin;
        public IReadOnlyList<MapItem> Points { get; } = points;
        public RoadNodeId? Node { get; } = node;
        public Snap? Target { get; set; }
        public MapDefinition? Moved { get; set; }
    }

    public string Name => "Select";

    public Keys Key => Keys.V;

    public MapDefinition? Preview => _drag?.Moved;

    public string Hint(IToolHost host) => _drag is not null
        ? "Drop to finish. Hold Alt to move one corner on its own and place it freely; Esc cancels."
        : "Click to select, Shift+click to add to the selection. Drag corners, edges, roads and junctions to reshape them.";

    public void Update(ToolInput input, IToolHost host)
    {
        var document = host.Document;
        if (!_pressed) UpdateHover(input, host);

        if (input.Pressed && input.OverMap)
        {
            _pressed = true;
            _pressHit = _hover;
            _pressWorld = input.World;
        }
        if (!_pressed) return;

        if (_drag is null && input.Down && Vector2.Distance(input.World, _pressWorld) > host.DragThresholdPx)
            _drag = StartDrag(document, input.Alt);
        if (_drag is not null) MoveDrag(_drag, input, host);

        if (!input.Released) return;
        if (_drag is not null) Drop(_drag, host);
        else Click(document, input.Shift);
        _pressed = false;
        _drag = null;
        _pressHit = null;
    }

    public bool Cancel()
    {
        if (_drag is null) return false;
        _drag = null;
        _pressed = false;
        return true;
    }

    public void Draw(ToolCanvas canvas)
    {
        if (_drag is { Target: { } target }) canvas.SnapMarker(target);
    }

    /// <summary>What is under the cursor, worked out again only when the cursor, the map or the zoom has changed.</summary>
    public Hit? Hover => _drag is null ? _hover : null;

    private void UpdateHover(ToolInput input, IToolHost host)
    {
        var map = host.Document.Map;
        if (!input.OverMap)
        {
            _hover = null;
            _hoverAt = new Vector2(float.NaN);
            return;
        }
        if (input.World == _hoverAt && ReferenceEquals(map, _hoverMap) && host.TolerancePx == _hoverTolerancePx) return;
        _hoverAt = input.World;
        _hoverMap = map;
        _hoverTolerancePx = host.TolerancePx;
        _hover = Picking.At(map, host.Document.Roads, host.Document.Fields, input.World.X, input.World.Y, host.TolerancePx);
    }

    private void Click(EditorDocument document, bool shift)
    {
        if (_pressHit is not { } hit)
        {
            if (!shift) document.Select([]);
            return;
        }
        if (shift) document.ToggleSelected(hit.Item);
        else document.Select([hit.Item]);
    }

    private Drag? StartDrag(EditorDocument document, bool single)
    {
        var map = document.Map;
        var roads = document.Roads;
        switch (_pressHit)
        {
            case { Item: CornerItem or BoundaryPointItem, Edge: null } hit:
                var at = PointEdits.PositionOf(map, hit.Item)!.Value;
                return new Drag(map, at, single ? [hit.Item] : PointEdits.PointsAt(map, at), null);
            case { Item: FieldItem or BoundaryItem, Edge: { } edge }:
            {
                var p = NearestPixelCorner(edge, document);
                var (withPoint, points) = PointEdits.InsertOnEdge(map, edge.A, edge.B, p);
                return new Drag(withPoint, p, points, null);
            }
            case { Item: RoadSegmentItem segment, Edge: { } edge }:
            {
                var p = NearestPixelCorner(edge, document);
                var (withNode, node) = RoadEdits.SplitSegment(map, segment.Segment, p);
                return new Drag(withNode, p, [], node);
            }
            case { Item: RoadNodeItem node }:
                return new Drag(map, roads.Node(node.Node).Position, [], node.Node);
            case { Item: FarmyardItem farmyard }:
                var yard = map.Farmyards.First(y => y.Id == farmyard.Farmyard);
                return new Drag(map, roads.Node(yard.Node).Position, [], yard.Node);
            case { Item: EntranceItem entrance } when map.Entrances.First(e => e.Id == entrance.Entrance) is PointEntrance point:
                return new Drag(map, roads.Node(point.Node).Position, [], point.Node);
            default:
                return null;
        }

        PixelPoint NearestPixelCorner(Edge edge, EditorDocument doc)
        {
            var (_, x, y) = Picking.ToSegment(_pressWorld.X, _pressWorld.Y, edge.A, edge.B);
            return new PixelPoint(Math.Clamp((int)Math.Round(x), 0, doc.WidthPx), Math.Clamp((int)Math.Round(y), 0, doc.HeightPx));
        }
    }

    private static void MoveDrag(Drag drag, ToolInput input, IToolHost host)
    {
        var target = host.Snap(input.World, SnapTargets.All, ignore: drag.Origin);
        if (drag.Moved is not null && target == drag.Target) return;
        drag.Target = target;
        drag.Moved = drag.Node is { } node
            ? RoadEdits.MoveNode(drag.Start, node, target.Point)
            : PointEdits.Move(drag.Start, drag.Points, target.Point.X - drag.Origin.X, target.Point.Y - drag.Origin.Y, host.Document.WidthPx, host.Document.HeightPx);
    }

    private static void Drop(Drag drag, IToolHost host)
    {
        if (drag.Target is not { } target) return;
        if (drag.Node is { } node)
        {
            var moved = RoadEdits.MoveNode(drag.Start, node, target.Point);
            host.Apply(target.Node is { } other && other != node
                ? EditResult.Done(RoadEdits.MergeNodes(moved, node, other), new RoadNodeItem(other))
                : EditResult.Done(moved, new RoadNodeItem(node)));
            return;
        }
        var onto = target is { Kind: SnapKind.Edge, Segment: null } ? target.Edge : null;
        host.Apply(PointEdits.MoveAndFit(drag.Start, host.Document.Fields, drag.Points,
            target.Point.X - drag.Origin.X, target.Point.Y - drag.Origin.Y, onto, target.Point));
    }
}
