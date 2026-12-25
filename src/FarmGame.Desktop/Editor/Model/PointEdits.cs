using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>
/// Edits on points: field corners (<see cref="CornerItem"/>) and boundary points (<see cref="BoundaryPointItem"/>).
/// Points in exactly the same place act as one, so shared edges stay shared.
/// </summary>
public static class PointEdits
{
    /// <summary>Every field corner and boundary point at <paramref name="at"/>.</summary>
    public static IReadOnlyList<MapItem> PointsAt(MapDefinition map, PixelPoint at)
    {
        var result = new List<MapItem>();
        foreach (var field in map.Fields)
            ForEachRing(field, (part, ring, points) =>
            {
                for (var i = 0; i < points.Count; i++)
                    if (points[i] == at) result.Add(new CornerItem(field.Id, part, ring, i));
            });
        foreach (var boundary in map.Boundaries)
            for (var i = 0; i < boundary.Points.Count; i++)
                if (boundary.Points[i] == at) result.Add(new BoundaryPointItem(boundary.Id, i));
        return result;
    }

    /// <summary>Where a point item is, or null if it isn't a point or no longer exists.</summary>
    public static PixelPoint? PositionOf(MapDefinition map, MapItem item) => item switch
    {
        CornerItem corner => corner.TryGetPosition(map),
        BoundaryPointItem point => point.TryGetPosition(map),
        _ => null,
    };

    /// <summary>
    /// The items as they stand in <paramref name="after"/>. Corners and boundary points are numbered by position in
    /// their ring, so they are found again by where they were: the same field's corners or the same boundary's
    /// points still there. A point no longer there is left out; other items are kept as they are.
    /// </summary>
    public static IReadOnlyList<MapItem> Carry(MapDefinition before, MapDefinition after, IEnumerable<MapItem> items)
    {
        var result = new List<MapItem>();
        foreach (var item in items)
        {
            if (item is not (CornerItem or BoundaryPointItem))
            {
                result.Add(item);
                continue;
            }
            if (PositionOf(before, item) is not { } at) continue;
            foreach (var point in PointsAt(after, at))
                if (SameOwner(point, item) && !result.Contains(point)) result.Add(point);
        }
        return result;
    }

    private static bool SameOwner(MapItem a, MapItem b) => (a, b) switch
    {
        (CornerItem x, CornerItem y) => x.Field == y.Field,
        (BoundaryPointItem x, BoundaryPointItem y) => x.Boundary == y.Boundary,
        _ => false,
    };

    /// <summary>
    /// Moves each point by (<paramref name="dx"/>, <paramref name="dy"/>), kept inside a
    /// <paramref name="widthPx"/> × <paramref name="heightPx"/> map. Fields aren't fitted: this is the raw move.
    /// </summary>
    public static MapDefinition Move(MapDefinition map, IReadOnlyCollection<MapItem> points, int dx, int dy, int widthPx, int heightPx)
    {
        PixelPoint Moved(PixelPoint p) => new(Math.Clamp(p.X + dx, 0, widthPx), Math.Clamp(p.Y + dy, 0, heightPx));

        var corners = points.OfType<CornerItem>().ToHashSet();
        var boundaryPoints = points.OfType<BoundaryPointItem>().ToHashSet();
        return map with
        {
            Fields = map.Fields.Select(field => MapRings(field, (part, ring, ringPoints) =>
                ringPoints.Select((p, i) => corners.Contains(new CornerItem(field.Id, part, ring, i)) ? Moved(p) : p).ToValueList())).ToValueList(),
            Boundaries = map.Boundaries.Select(boundary => boundary with
            {
                Points = boundary.Points.Select((p, i) => boundaryPoints.Contains(new BoundaryPointItem(boundary.Id, i)) ? Moved(p) : p).ToValueList(),
            }).ToValueList(),
        };
    }

    /// <summary>
    /// Adds <paramref name="point"/> between <paramref name="a"/> and <paramref name="b"/> on every field edge and
    /// boundary edge that runs between them, in either direction.
    /// </summary>
    /// <returns>The map and every point now at <paramref name="point"/>.</returns>
    public static (MapDefinition Map, IReadOnlyList<MapItem> Added) InsertOnEdge(MapDefinition map, PixelPoint a, PixelPoint b, PixelPoint point)
    {
        bool IsEdge(PixelPoint p, PixelPoint q) => (p == a && q == b) || (p == b && q == a);

        var fields = map.Fields.Select(field => MapRings(field, (_, _, ring) =>
        {
            for (var i = 0; i < ring.Count; i++)
                if (IsEdge(ring[i], ring[(i + 1) % ring.Count])) return Insert(ring, i + 1, point);
            return ring;
        })).ToValueList();
        var boundaries = map.Boundaries.Select(boundary =>
        {
            for (var i = 0; i + 1 < boundary.Points.Count; i++)
                if (IsEdge(boundary.Points[i], boundary.Points[i + 1])) return boundary with { Points = Insert(boundary.Points, i + 1, point) };
            return boundary;
        }).ToValueList();

        var result = map with { Fields = fields, Boundaries = boundaries };
        return (result, PointsAt(result, point));
    }

    /// <summary>
    /// Moves the points as <see cref="Move"/> does and fits the fields that changed. When the move ends on an edge
    /// (<paramref name="onto"/>, at <paramref name="at"/>), the point is added to that edge too, so the two share it.
    /// Selects the points at <paramref name="at"/> once fitted, as fitting renumbers the corners it reshapes.
    /// </summary>
    public static EditResult MoveAndFit(MapDefinition map, FieldLayer layer, IReadOnlyCollection<MapItem> points, int dx, int dy, Edge? onto, PixelPoint at)
    {
        var moved = Move(map, points, dx, dy, layer.WidthPx, layer.HeightPx);
        if (onto is { } edge) moved = InsertOnEdge(moved, edge.A, edge.B, at).Map;
        var result = FieldFitting.Fit(moved, layer, ChangedFields(map, moved), []);
        return result is Applied fitted ? EditResult.Done(fitted.Map, PointsAt(fitted.Map, at)) : result;
    }

    /// <summary>Adds each snapped point to the edge it snapped to (<see cref="InsertOnEdge"/>).</summary>
    public static MapDefinition InsertOnEdges(MapDefinition map, IEnumerable<Snap> snaps)
    {
        foreach (var snap in snaps)
            if (snap is { Kind: SnapKind.Edge, Edge: { } edge, Segment: null }) map = InsertOnEdge(map, edge.A, edge.B, snap.Point).Map;
        return map;
    }

    /// <summary>Fields that are new or different instances in <paramref name="after"/>, in its order.</summary>
    public static IReadOnlyList<FieldId> ChangedFields(MapDefinition before, MapDefinition after)
    {
        var old = before.Fields.ToHashSet(ReferenceEqualityComparer.Instance);
        return after.Fields.Where(f => !old.Contains(f)).Select(f => f.Id).ToList();
    }

    /// <summary>
    /// Deletes every field corner and boundary point at the positions. A ring left with fewer than 3 corners goes
    /// (an outer ring takes its part, and a field with no parts left goes); a boundary left with one point goes.
    /// </summary>
    public static EditResult DeleteAt(MapDefinition map, FieldLayer layer, IReadOnlySet<PixelPoint> positions)
    {
        if (positions.Count == 0) return EditResult.Done(map);

        var changed = new List<FieldId>();
        var fields = new List<Field>();
        foreach (var field in map.Fields)
        {
            var parts = new List<FieldPart>();
            foreach (var part in field.Parts)
            {
                var outer = part.Outer.Where(p => !positions.Contains(p)).ToValueList();
                if (outer.Count < 3) continue;
                var islands = part.Islands.Select(i => i.Where(p => !positions.Contains(p)).ToValueList()).Where(i => i.Count >= 3).ToValueList();
                parts.Add(new FieldPart(outer, islands));
            }
            var edited = field with { Parts = parts.ToValueList() };
            if (edited == field)
            {
                fields.Add(field);
                continue;
            }
            if (parts.Count > 0)
            {
                fields.Add(edited);
                changed.Add(field.Id);
            }
        }

        var boundaries = map.Boundaries
            .Select(b => b with { Points = b.Points.Where(p => !positions.Contains(p)).ToValueList() })
            .Where(b => b.Points.Count >= 2)
            .ToValueList();
        var result = MapCleanup.RemoveDangling(map with { Fields = fields.ToValueList(), Boundaries = boundaries });
        return FieldFitting.Fit(result, layer, changed, []);
    }

    internal static void ForEachRing(Field field, Action<int, int, ValueList<PixelPoint>> action)
    {
        for (var p = 0; p < field.Parts.Count; p++)
        {
            var part = field.Parts[p];
            action(p, 0, part.Outer);
            for (var i = 0; i < part.Islands.Count; i++) action(p, i + 1, part.Islands[i]);
        }
    }

    /// <summary>The field with each ring replaced by <paramref name="map"/>(part, ring, points); the same instance if nothing changed.</summary>
    internal static Field MapRings(Field field, Func<int, int, ValueList<PixelPoint>, ValueList<PixelPoint>> map)
    {
        var parts = field.Parts.Select((part, p) => new FieldPart(
            map(p, 0, part.Outer),
            part.Islands.Select((island, i) => map(p, i + 1, island)).ToValueList())).ToValueList();
        return parts == field.Parts ? field : field with { Parts = parts };
    }

    private static ValueList<PixelPoint> Insert(ValueList<PixelPoint> points, int index, PixelPoint point) =>
        points.Take(index).Append(point).Concat(points.Skip(index)).ToValueList();
}
