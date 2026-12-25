using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;
using FarmGame.Desktop.Editor.Model;
using FarmGame.Desktop.Editor.Tools;
using Microsoft.Xna.Framework;

namespace FarmGame.Desktop.Editor;

/// <summary>
/// Outlines a map item on the canvas, for the selection and for what is under the cursor. Allocates nothing once a
/// section entrance's line, kept until the map changes, has been worked out.
/// </summary>
public sealed class ItemDrawing
{
    private readonly Dictionary<EntranceId, IReadOnlyList<(double X, double Y)>> _sections = [];
    private MapDefinition? _sectionsOf;

    /// <param name="handles">Also marks a field's corners, which can be dragged.</param>
    public void Draw(ToolCanvas canvas, MapDefinition map, RoadNetwork roads, MapItem item, Color colour, float thicknessPx, bool handles)
    {
        switch (item)
        {
            case FieldItem field:
                DrawField(canvas, map, field.Field, colour, thicknessPx, handles);
                break;
            case CornerItem or BoundaryPointItem when PointEdits.PositionOf(map, item) is { } at:
                canvas.Handle(at, EditorStyle.PointMarkSizePx, colour);
                break;
            case RoadNodeItem node when roads.HasNode(node.Node):
                canvas.Handle(roads.Node(node.Node).Position, EditorStyle.PointMarkSizePx, colour);
                break;
            case RoadSegmentItem segment:
                for (var i = 0; i < map.RoadSegments.Count; i++)
                    if (map.RoadSegments[i] is var s && s.Id == segment.Segment)
                        canvas.Line(roads.Node(s.From).Position, roads.Node(s.To).Position, thicknessPx, colour);
                break;
            case BoundaryItem boundary:
                for (var i = 0; i < map.Boundaries.Count; i++)
                    if (map.Boundaries[i].Id == boundary.Boundary) canvas.Polyline(map.Boundaries[i].Points, closed: false, thicknessPx, colour);
                break;
            case FarmyardItem farmyard:
                for (var i = 0; i < map.Farmyards.Count; i++)
                    if (map.Farmyards[i].Id == farmyard.Farmyard) canvas.Handle(roads.Node(map.Farmyards[i].Node).Position, EditorStyle.FarmyardMarkSizePx, colour);
                break;
            case EntranceItem entrance:
                for (var i = 0; i < map.Entrances.Count; i++)
                    if (map.Entrances[i].Id == entrance.Entrance) DrawEntrance(canvas, map, roads, map.Entrances[i], colour, thicknessPx);
                break;
        }
    }

    private static void DrawField(ToolCanvas canvas, MapDefinition map, FieldId id, Color colour, float thicknessPx, bool handles)
    {
        for (var f = 0; f < map.Fields.Count; f++)
        {
            if (map.Fields[f].Id != id) continue;
            var parts = map.Fields[f].Parts;
            for (var p = 0; p < parts.Count; p++)
            {
                DrawRing(canvas, parts[p].Outer, colour, thicknessPx, handles);
                for (var r = 0; r < parts[p].Islands.Count; r++) DrawRing(canvas, parts[p].Islands[r], colour, thicknessPx, handles);
            }
        }
    }

    private static void DrawRing(ToolCanvas canvas, IReadOnlyList<PixelPoint> ring, Color colour, float thicknessPx, bool handles)
    {
        canvas.Polyline(ring, closed: true, thicknessPx, colour);
        if (!handles) return;
        for (var i = 0; i < ring.Count; i++) canvas.Square(ring[i], EditorStyle.CornerMarkSizePx, colour);
    }

    private void DrawEntrance(ToolCanvas canvas, MapDefinition map, RoadNetwork roads, Entrance entrance, Color colour, float thicknessPx)
    {
        switch (entrance)
        {
            case PointEntrance point:
                canvas.Handle(roads.Node(point.Node).Position, EditorStyle.EntranceMarkSizePx, colour);
                break;
            case SectionEntrance section when SectionLine(map, roads, section) is { } points:
                for (var i = 1; i < points.Count; i++)
                    canvas.Line(new Vector2((float)points[i - 1].X, (float)points[i - 1].Y), new Vector2((float)points[i].X, (float)points[i].Y),
                        thicknessPx + EditorStyle.EntranceExtraThicknessPx, colour);
                break;
        }
    }

    private IReadOnlyList<(double X, double Y)>? SectionLine(MapDefinition map, RoadNetwork roads, SectionEntrance section)
    {
        if (!ReferenceEquals(map, _sectionsOf))
        {
            _sections.Clear();
            _sectionsOf = map;
        }
        if (_sections.TryGetValue(section.Id, out var cached)) return cached;
        if (map.MetresPerPixel is not { } mpp || ChainPath.Resolve(roads, section) is not { } path) return null;
        var points = path.Polyline(section.StartMetres / mpp, section.EndMetres / mpp);
        _sections[section.Id] = points;
        return points;
    }
}
