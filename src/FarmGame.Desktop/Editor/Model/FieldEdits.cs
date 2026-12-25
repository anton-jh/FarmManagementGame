using Clipper2Lib;
using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>Edits on whole fields. Every edit that changes a field's shape fits it to its neighbours (<see cref="FieldFitting"/>).</summary>
public static class FieldEdits
{
    /// <summary>
    /// A new field covering the ring, named after its ID. Corners that snapped to a neighbour's edge are added to
    /// that edge first, so the two share it exactly.
    /// </summary>
    public static EditResult Add(MapDefinition map, FieldLayer layer, IReadOnlyList<PixelPoint> ring, IEnumerable<Snap> snaps)
    {
        var parts = FieldShapes.ToParts(FieldShapes.Ring(ring));
        if (parts.Count == 0) return EditResult.Refused("The outline has no area.");

        var withCorners = PointEdits.InsertOnEdges(map, snaps);
        if (FieldFitting.Fit(withCorners, layer, PointEdits.ChangedFields(map, withCorners), []) is not Applied neighbours)
            return EditResult.Refused("The corners can't be added to the fields next to this one.");

        var id = NextId.After(map.Fields, f => f.Id);
        var field = new Field(id, $"Field {id.Value}", parts);
        return FieldFitting.Fit(neighbours.Map with { Fields = neighbours.Map.Fields.Add(field) }, layer, [id], [new FieldItem(id)]);
    }

    /// <summary>Cuts the area inside the ring out of the field. A ring over the field's edge cuts the edge back.</summary>
    public static EditResult AddIsland(MapDefinition map, FieldLayer layer, FieldId id, IReadOnlyList<PixelPoint> ring)
    {
        var (index, field) = Find(map, id);
        var cut = field with { Parts = FieldShapes.ToParts(FieldShapes.Difference(FieldShapes.Of(field), FieldShapes.Ring(ring))) };
        if (Pixels(cut, layer).PixelCount == Pixels(field, layer).PixelCount)
            return EditResult.Refused($"The island doesn't cover any of field '{field.Name}'.");
        return FieldFitting.Fit(map with { Fields = map.Fields.SetItem(index, cut) }, layer, [id], [new FieldItem(id)]);
    }

    /// <summary>
    /// Cuts the field in two along a line drawn across it; the line is carried on straight past its ends. The larger
    /// piece keeps the field's ID and name, the other becomes a new field. Each entrance goes with the nearer piece.
    /// </summary>
    public static EditResult Split(MapDefinition map, FieldLayer layer, FieldId id, IReadOnlyList<PixelPoint> cut)
    {
        var (index, field) = Find(map, id);
        var line = cut.Where((p, i) => i == 0 || p != cut[i - 1]).ToList();
        if (line.Count < 2) return EditResult.Refused("Draw the cut line with at least two points.");

        var shape = FieldShapes.Of(field);
        if (SideOf(shape, line) is not { } side) return EditResult.Refused("The cut line crosses itself.");
        var first = field with { Parts = FieldShapes.ToParts(FieldShapes.Intersect(shape, side)) };
        var second = field with { Parts = FieldShapes.ToParts(FieldShapes.Difference(shape, FieldShapes.Of(first))) };
        var firstPixels = Pixels(first, layer);
        var secondPixels = Pixels(second, layer);
        if (firstPixels.IsEmpty || secondPixels.IsEmpty) return EditResult.Refused($"The cut line doesn't divide field '{field.Name}'.");

        var (kept, split, keptPixels, splitPixels) = firstPixels.PixelCount >= secondPixels.PixelCount
            ? (first, second, firstPixels, secondPixels)
            : (second, first, secondPixels, firstPixels);
        var newId = NextId.After(map.Fields, f => f.Id);
        var added = split with { Id = newId, Name = $"Field {newId.Value}" };

        var roads = map.Roads();
        var entrances = map.Entrances.Select(e =>
        {
            if (e.Field != id || EntrancePosition(e, roads, map.MetresPerPixel) is not var (x, y)) return e;
            return splitPixels.DistanceTo(x, y) < keptPixels.DistanceTo(x, y) ? e with { Field = newId } : e;
        }).ToValueList();

        var result = map with { Fields = map.Fields.SetItem(index, kept).Add(added), Entrances = entrances };
        return FieldFitting.Fit(result, layer, [id, newId], [new FieldItem(id), new FieldItem(newId)]);
    }

    /// <summary>Makes the fields one field; the first keeps its ID and name and takes over the others' entrances.</summary>
    public static EditResult Join(MapDefinition map, FieldLayer layer, IReadOnlyList<FieldId> ids)
    {
        var distinct = ids.Distinct().ToList();
        if (distinct.Count < 2) return EditResult.Refused("Select at least two fields to join.");
        var (index, survivor) = Find(map, distinct[0]);
        var shape = new Paths64();
        foreach (var id in distinct) shape = FieldShapes.Union(shape, FieldShapes.Of(Find(map, id).Field));
        var joined = survivor with { Parts = FieldShapes.ToParts(shape) };

        var others = distinct.Skip(1).ToHashSet();
        var result = map with
        {
            Fields = map.Fields.SetItem(index, joined).Where(f => !others.Contains(f.Id)).ToValueList(),
            Entrances = map.Entrances.Select(e => others.Contains(e.Field) ? e with { Field = survivor.Id } : e).ToValueList(),
        };
        return FieldFitting.Fit(result, layer, [survivor.Id], [new FieldItem(survivor.Id)]);
    }

    /// <summary>Deletes the fields and their entrances.</summary>
    public static MapDefinition Delete(MapDefinition map, IReadOnlyCollection<FieldId> ids) =>
        MapCleanup.RemoveDangling(map with { Fields = map.Fields.Where(f => !ids.Contains(f.Id)).ToValueList() });

    public static EditResult Rename(MapDefinition map, FieldId id, string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return EditResult.Refused("A field needs a name.");
        var (index, field) = Find(map, id);
        return EditResult.Done(map with { Fields = map.Fields.SetItem(index, field with { Name = name.Trim() }) }, new FieldItem(id));
    }

    internal static (int Index, Field Field) Find(MapDefinition map, FieldId id)
    {
        for (var i = 0; i < map.Fields.Count; i++)
            if (map.Fields[i].Id == id) return (i, map.Fields[i]);
        throw new ArgumentException($"The map has no {id}.", nameof(id));
    }

    private static PixelSpans Pixels(Field field, FieldLayer layer) => FieldRasteriser.Rasterise(field, layer.WidthPx, layer.HeightPx);

    /// <summary>
    /// The area on one side of the line, as a closed shape: the line, carried on past both ends to a square well
    /// outside the field, closed round that square. Null if the outline crosses itself.
    /// </summary>
    private static Paths64? SideOf(Paths64 shape, IReadOnlyList<PixelPoint> line)
    {
        var bounds = Clipper.GetBounds(shape);
        foreach (var p in line)
        {
            bounds.left = Math.Min(bounds.left, p.X);
            bounds.right = Math.Max(bounds.right, p.X);
            bounds.top = Math.Min(bounds.top, p.Y);
            bounds.bottom = Math.Max(bounds.bottom, p.Y);
        }
        var margin = Math.Max(bounds.right - bounds.left, bounds.bottom - bounds.top) + 16;
        var square = new Rect64(bounds.left - margin, bounds.top - margin, bounds.right + margin, bounds.bottom + margin);

        var start = ExitPoint(square, line[0], line[1]);
        var end = ExitPoint(square, line[^1], line[^2]);
        var ring = new List<PixelPoint> { start };
        ring.AddRange(line);
        ring.Add(end);

        // Walk clockwise round the square from the end back to the start, adding the corners passed.
        var corners = new[]
        {
            new PixelPoint((int)square.left, (int)square.top), new PixelPoint((int)square.right, (int)square.top),
            new PixelPoint((int)square.right, (int)square.bottom), new PixelPoint((int)square.left, (int)square.bottom),
        };
        var perimeter = 2 * (square.right - square.left + square.bottom - square.top);
        var from = PerimeterPosition(square, end);
        var to = PerimeterPosition(square, start);
        var distance = (to - from + perimeter) % perimeter;
        foreach (var corner in corners.OrderBy(c => (PerimeterPosition(square, c) - from + perimeter) % perimeter))
        {
            var along = (PerimeterPosition(square, corner) - from + perimeter) % perimeter;
            if (along > 0 && along < distance) ring.Add(corner);
        }

        var outline = ring.Where((p, i) => p != ring[(i + ring.Count - 1) % ring.Count]).ToList();
        if (outline.Count < 3 || RingChecks.FindSelfIntersection(outline) is not null) return null;
        return [FieldShapes.ToPath(outline)];
    }

    /// <summary>Where the ray from <paramref name="from"/> away from <paramref name="back"/> leaves the square, to the nearest pixel corner on its edge.</summary>
    private static PixelPoint ExitPoint(Rect64 square, PixelPoint from, PixelPoint back)
    {
        double dx = from.X - back.X, dy = from.Y - back.Y;
        var tx = dx > 0 ? (square.right - from.X) / dx : dx < 0 ? (square.left - from.X) / dx : double.PositiveInfinity;
        var ty = dy > 0 ? (square.bottom - from.Y) / dy : dy < 0 ? (square.top - from.Y) / dy : double.PositiveInfinity;
        if (tx <= ty)
            return new PixelPoint((int)(dx > 0 ? square.right : square.left), (int)Math.Clamp(Math.Round(from.Y + dy * tx), square.top, square.bottom));
        return new PixelPoint((int)Math.Clamp(Math.Round(from.X + dx * ty), square.left, square.right), (int)(dy > 0 ? square.bottom : square.top));
    }

    /// <summary>Distance clockwise round the square's edge from its top-left corner to a point on the edge.</summary>
    private static long PerimeterPosition(Rect64 square, PixelPoint p)
    {
        long width = square.right - square.left, height = square.bottom - square.top;
        if (p.Y == square.top) return p.X - square.left;
        if (p.X == square.right) return width + p.Y - square.top;
        if (p.Y == square.bottom) return width + height + square.right - p.X;
        return 2 * width + height + square.bottom - p.Y;
    }

    /// <summary>A point that stands for the entrance: its node, or the middle of its stretch of road.</summary>
    private static (double X, double Y)? EntrancePosition(Entrance entrance, RoadNetwork roads, double? metresPerPixel)
    {
        switch (entrance)
        {
            case PointEntrance point:
                var p = roads.Node(point.Node).Position;
                return (p.X, p.Y);
            case SectionEntrance section when ChainPath.Resolve(roads, section) is { } path:
                var middlePx = metresPerPixel is { } mpp ? (section.StartMetres + section.EndMetres) / 2 / mpp : path.LengthPx / 2;
                var (x, y, _) = path.PointAt(middlePx);
                return (x, y);
            default:
                return null;
        }
    }
}
