using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;
using FarmGame.Desktop.Editor.Model;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Editor.Tools;

/// <summary>
/// N: click a road beside a field for a point entrance (a junction is made there if needed), or drag along the
/// road for an entrance along a stretch of it. The entrance goes to the nearest field.
/// </summary>
public sealed class EntranceTool : IEditorTool
{
    private Snap? _cursor;
    private Snap? _start;
    private Vector2 _startWorld;

    public string Name => "Entrance";

    public Keys Key => Keys.N;

    public bool NeedsScale => true;

    public string Hint(IToolHost host) => _start is null
        ? "Click a road or junction beside a field for an entrance there, or drag along the road for an entrance along it."
        : "Let go on the same road to mark the stretch. Esc cancels.";

    public void Update(ToolInput input, IToolHost host)
    {
        _cursor = input.OverMap ? host.Snap(input.World, SnapTargets.Roads) : null;
        if (input.Pressed && _cursor is { } press)
        {
            if (press.Node is null && press.Segment is null)
            {
                host.ShowMessage("Click on a road beside the field.");
                return;
            }
            _start = press;
            _startWorld = input.World;
        }
        if (!input.Released || _start is not { } start) return;
        _start = null;

        if (Vector2.Distance(input.World, _startWorld) <= host.DragThresholdPx) host.Apply(AddPoint(start, host));
        else if (_cursor is { } end && (end.Node is not null || end.Segment is not null)) host.Apply(AddSection(start, end, host));
        else host.ShowMessage("Let go on the road the entrance runs along.");
    }

    public bool Cancel()
    {
        if (_start is null) return false;
        _start = null;
        return true;
    }

    public void Draw(ToolCanvas canvas)
    {
        if (_start is { } start && _cursor is { } cursor) canvas.Line(start.Point, cursor.Point, EditorStyle.DrawingThicknessPx + EditorStyle.EntranceExtraThicknessPx, EditorStyle.DrawingColour);
        if (_cursor is { } snap) canvas.SnapMarker(snap);
    }

    private static EditResult AddPoint(Snap at, IToolHost host)
    {
        var document = host.Document;
        var (map, node) = RoadEdits.Place(document.Map, at.ToRoadAnchor());
        var position = map.Roads().Node(node).Position;
        if (NearestField(document, position.X, position.Y) is not { } field) return EditResult.Refused(NoField);
        return EntranceEdits.AddPoint(map, field, node);
    }

    private static EditResult AddSection(Snap from, Snap to, IToolHost host)
    {
        var document = host.Document;
        var roads = document.Roads;
        var metresPerPixel = document.Map.MetresPerPixel!.Value;

        RoadStretch? best = null;
        foreach (var a in SegmentsOf(from, roads))
        foreach (var b in SegmentsOf(to, roads))
        {
            if (EntranceEdits.FindStretch(roads, a, from.Point, b, to.Point) is not { } stretch) continue;
            if (best is null || (stretch.Segments.Count, stretch.EndPx - stretch.StartPx).CompareTo((best.Segments.Count, best.EndPx - best.StartPx)) < 0)
                best = stretch;
        }
        if (best is null) return EditResult.Refused("Those two points aren't joined by road.");
        if (best.EndPx - best.StartPx < 1) return EditResult.Refused("Drag along the road to mark the stretch.");

        var probe = new SectionEntrance(new EntranceId(1), new FieldId(1), best.Segments, best.StartPx, best.EndPx);
        var (x, y) = ChainPath.Resolve(roads, probe)!.PointAt((best.StartPx + best.EndPx) / 2);
        if (NearestField(document, x, y) is not { } field) return EditResult.Refused(NoField);
        return EntranceEdits.AddSection(document.Map, field, best, metresPerPixel);
    }

    private static IEnumerable<RoadSegmentId> SegmentsOf(Snap snap, RoadNetwork roads) =>
        snap.Segment is { } segment ? [segment] : roads.SegmentsAtNode(snap.Node!.Value).Select(s => s.Id);

    private const string NoField = "The map has no field for an entrance.";

    /// <summary>The field whose edge is nearest (x, y), or null if no field covers any pixels.</summary>
    private static FieldId? NearestField(EditorDocument document, double x, double y)
    {
        FieldId? best = null;
        var bestGap = double.PositiveInfinity;
        foreach (var (field, pixels) in document.Fields.Fields)
        {
            var gap = pixels.DistanceTo(x, y);
            if (gap < bestGap)
            {
                bestGap = gap;
                best = field.Id;
            }
        }
        return best;
    }
}
