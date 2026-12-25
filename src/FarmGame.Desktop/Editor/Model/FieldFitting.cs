using Clipper2Lib;
using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>
/// Makes edited fields give way to the fields around them, so no two fields ever share a pixel. Each edited field
/// is cleaned up (a ring that crosses itself is read even-odd), then cut back to everything outside it.
/// </summary>
public static class FieldFitting
{
    /// <summary>
    /// Cutting can round a corner a fraction of a pixel into a neighbour; leftover shared pixels are cut out as
    /// squares. A field still sharing pixels after this many passes is refused, not saved.
    /// </summary>
    private const int MaxOverlapPasses = 3;

    /// <summary>Fits the fields in <paramref name="changed"/>, in that order; each gives way to all the others as they stand by then.</summary>
    /// <param name="layer">Pixels of an earlier version of the map; fields that haven't changed keep theirs.</param>
    public static EditResult Fit(MapDefinition map, FieldLayer layer, IReadOnlyList<FieldId> changed, IReadOnlyList<MapItem> select)
    {
        layer = layer.WithFields(map.Fields);
        foreach (var id in changed)
        {
            var index = IndexOf(map, id);
            if (index < 0) continue;
            var field = map.Fields[index];
            if (FitOne(field, map, layer) is not { } fitted)
                return EditResult.Refused($"Field '{field.Name}' can't be fitted between the fields around it.");
            if (fitted.Parts.Count == 0)
                return EditResult.Refused($"Field '{field.Name}' would be left without any pixels.");
            map = map with { Fields = map.Fields.SetItem(index, fitted) };
            layer = layer.WithFields(map.Fields);
        }
        return EditResult.Done(map, select);
    }

    private static Field? FitOne(Field field, MapDefinition map, FieldLayer layer)
    {
        var shape = FieldShapes.Of(field);
        var bounds = Clipper.GetBounds(shape);
        var others = layer.Fields.Where(f => f.Field.Id != field.Id && Overlaps(bounds, f.Pixels)).ToList();

        var neighbours = new Paths64();
        foreach (var other in others) neighbours = FieldShapes.Union(neighbours, FieldShapes.Of(other.Field));
        shape = FieldShapes.Difference(shape, neighbours);

        for (var pass = 0; ; pass++)
        {
            var fitted = WithoutEmptyParts(field with { Parts = FieldShapes.ToParts(shape) }, layer.WidthPx, layer.HeightPx);
            var pixels = FieldRasteriser.Rasterise(fitted, layer.WidthPx, layer.HeightPx);
            var shared = PixelSpans.Empty;
            foreach (var other in others) shared = shared.Union(pixels.Intersect(other.Pixels));
            if (shared.IsEmpty) return fitted;
            if (pass == MaxOverlapPasses) return null;
            shape = FieldShapes.Difference(shape, FieldShapes.Squares(shared));
        }
    }

    /// <summary>Parts too thin to hold a pixel centre add nothing to the field.</summary>
    private static Field WithoutEmptyParts(Field field, int widthPx, int heightPx)
    {
        var kept = field.Parts.Where(p => !FieldRasteriser.Rasterise(new Field(field.Id, field.Name, [p]), widthPx, heightPx).IsEmpty);
        return field with { Parts = kept.ToValueList() };
    }

    private static bool Overlaps(Rect64 bounds, PixelSpans pixels) =>
        !pixels.IsEmpty && pixels.Left <= bounds.right && pixels.Right >= bounds.left && pixels.Top <= bounds.bottom && pixels.Bottom >= bounds.top;

    private static int IndexOf(MapDefinition map, FieldId id)
    {
        for (var i = 0; i < map.Fields.Count; i++)
            if (map.Fields[i].Id == id) return i;
        return -1;
    }
}
