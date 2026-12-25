using Clipper2Lib;
using FarmGame.Core.Collections;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>
/// Area operations on field shapes, in exact integer coordinates (Clipper2's <see cref="Clipper64"/>). A shape is a
/// set of closed paths with Clipper's orientation (outer rings one way, holes the other), so the non-zero fill
/// rule reads it correctly. Corners where an edge is cut are rounded to whole pixels.
/// </summary>
public static class FieldShapes
{
    /// <summary>What the field covers by the rasteriser's rules: each part's outer ring less its islands, every ring read even-odd.</summary>
    public static Paths64 Of(Field field) => Of(field.Parts);

    public static Paths64 Of(IEnumerable<FieldPart> parts)
    {
        var result = new Paths64();
        foreach (var part in parts)
        {
            var islands = new Paths64();
            foreach (var island in part.Islands) islands.AddRange(Ring(island));
            result = Union(result, Difference(Ring(part.Outer), Union(islands, [])));
        }
        return result;
    }

    /// <summary>What a single closed ring covers, read even-odd, so a ring that crosses itself still gives a clean shape.</summary>
    public static Paths64 Ring(IReadOnlyList<PixelPoint> ring) =>
        Execute(ClipType.Union, [ToPath(ring)], [], FillRule.EvenOdd);

    public static Paths64 Union(Paths64 a, Paths64 b) => Execute(ClipType.Union, a, b, FillRule.NonZero);

    public static Paths64 Difference(Paths64 a, Paths64 b) => Execute(ClipType.Difference, a, b, FillRule.NonZero);

    public static Paths64 Intersect(Paths64 a, Paths64 b) => Execute(ClipType.Intersection, a, b, FillRule.NonZero);

    /// <summary>One square per pixel run row, for cutting pixels out of a shape.</summary>
    public static Paths64 Squares(PixelSpans pixels)
    {
        var result = new Paths64();
        for (var y = pixels.Top; y < pixels.Bottom; y++)
        {
            var runs = pixels.Row(y);
            for (var i = 0; i < runs.Length; i += 2)
                result.Add([new Point64(runs[i], y), new Point64(runs[i + 1], y), new Point64(runs[i + 1], y + 1), new Point64(runs[i], y + 1)]);
        }
        return result;
    }

    /// <summary>The shape as field parts: each outer ring with the holes directly inside it; shapes inside holes become parts of their own.</summary>
    public static ValueList<FieldPart> ToParts(Paths64 shape)
    {
        var tree = new PolyTree64();
        var clipper = new Clipper64 { PreserveCollinear = true };
        clipper.AddSubject(shape);
        clipper.Execute(ClipType.Union, FillRule.NonZero, tree);

        var parts = new List<FieldPart>();
        for (var i = 0; i < tree.Count; i++) AddParts(tree.Child(i), parts);
        return parts.ToValueList();
    }

    public static Path64 ToPath(IReadOnlyList<PixelPoint> ring)
    {
        var path = new Path64(ring.Count);
        foreach (var p in ring) path.Add(new Point64(p.X, p.Y));
        return path;
    }

    private static void AddParts(PolyPath64 outer, List<FieldPart> parts)
    {
        var islands = new List<ValueList<PixelPoint>>();
        for (var h = 0; h < outer.Count; h++)
        {
            var hole = outer.Child(h);
            islands.Add(ToRing(hole.Polygon!));
            for (var k = 0; k < hole.Count; k++) AddParts(hole.Child(k), parts);
        }
        parts.Add(new FieldPart(ToRing(outer.Polygon!), islands.ToValueList()));
    }

    private static ValueList<PixelPoint> ToRing(Path64 path) => path.Select(p => new PixelPoint(checked((int)p.X), checked((int)p.Y))).ToValueList();

    private static Paths64 Execute(ClipType type, Paths64 subject, Paths64 clip, FillRule rule)
    {
        var clipper = new Clipper64 { PreserveCollinear = true };
        clipper.AddSubject(subject);
        if (clip.Count > 0) clipper.AddClip(clip);
        var solution = new Paths64();
        clipper.Execute(type, rule, solution);
        return solution;
    }
}
