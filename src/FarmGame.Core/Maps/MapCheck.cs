using System.Globalization;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Core.Maps;

/// <summary>Something that stops a map from being played, in plain words, with where on the map it is if that is known.</summary>
public sealed record MapProblem(string Message, PixelPoint? Location);

/// <summary>
/// Finds what makes a valid map unplayable: no scale, no farmyard, broken fields, entrances too far from their
/// field, and fields a vehicle can't reach from a farmyard.
/// <para>
/// Access rules (02-world-and-map): from a road into a field only through an entrance, or where the road runs
/// inside the field; from a field into another wherever they share an edge. A boundary blocks the implied access
/// where it lies, but not an entrance. Roads count only if they connect to a farmyard.
/// </para>
/// </summary>
public static class MapCheck
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static IReadOnlyList<MapProblem> Run(MapDefinition map, int widthPx, int heightPx, MapRules rules) =>
        Run(map, new FieldLayer(map.Fields, widthPx, heightPx), widthPx, heightPx, rules);

    /// <param name="fields">The map's fields, already worked out.</param>
    public static IReadOnlyList<MapProblem> Run(MapDefinition map, FieldLayer fields, int widthPx, int heightPx, MapRules rules)
    {
        var problems = new List<MapProblem>();
        var roads = map.Roads();

        if (map.MetresPerPixel is null) problems.Add(new MapProblem("The map's scale isn't set.", null));
        if (map.Farmyards.Count == 0) problems.Add(new MapProblem("The map has no farmyard.", null));
        foreach (var farmyard in map.Farmyards)
            if (roads.SegmentsAtNode(farmyard.Node).Count == 0)
                problems.Add(new MapProblem($"Farmyard '{farmyard.Name}' isn't on a road.", roads.Node(farmyard.Node).Position));

        CheckFields(fields, problems);
        CheckOverlaps(fields, problems);

        foreach (var entrance in map.Entrances)
            if (entrance is PointEntrance point && roads.SegmentsAtNode(point.Node).Count == 0)
                problems.Add(new MapProblem($"An entrance to {FieldName(fields, entrance.Field)} isn't on a road.", roads.Node(point.Node).Position));

        // Everything below measures in metres.
        if (map.MetresPerPixel is not { } metresPerPixel) return problems;

        var maxGapPx = rules.EntranceMaxGapMetres / metresPerPixel;
        foreach (var entrance in map.Entrances) CheckEntranceDistance(entrance, fields, roads, metresPerPixel, maxGapPx, problems);

        new AccessCheck(map, fields, roads, widthPx, heightPx, metresPerPixel).Run(problems);
        return problems;
    }

    private static void CheckFields(FieldLayer fields, List<MapProblem> problems)
    {
        foreach (var (field, pixels) in fields.Fields)
        {
            foreach (var part in field.Parts)
            foreach (var ring in part.Islands.Prepend(part.Outer))
                if (RingChecks.FindSelfIntersection(ring) is { } at)
                {
                    problems.Add(new MapProblem($"The edge of field '{field.Name}' crosses itself.", at));
                    break;
                }
            if (pixels.IsEmpty)
                problems.Add(new MapProblem($"Field '{field.Name}' covers no pixels.", field.Parts[0].Outer[0]));
        }
    }

    private static void CheckOverlaps(FieldLayer fields, List<MapProblem> problems)
    {
        var all = fields.Fields;
        if (all.Count < 2) return;
        var top = all.Min(f => f.Pixels.IsEmpty ? int.MaxValue : f.Pixels.Top);
        var bottom = all.Max(f => f.Pixels.IsEmpty ? int.MinValue : f.Pixels.Bottom);
        var reported = new HashSet<(int, int)>();
        var row = new List<(int Start, int End, int Field)>();
        for (var y = top; y < bottom; y++)
        {
            row.Clear();
            for (var f = 0; f < all.Count; f++)
            {
                var runs = all[f].Pixels.Row(y);
                for (var i = 0; i < runs.Length; i += 2) row.Add((runs[i], runs[i + 1], f));
            }
            row.Sort();
            for (var i = 1; i < row.Count; i++)
            {
                // Any earlier run may reach past this one's start, not only the previous one. Rows hold few runs.
                for (var j = 0; j < i; j++)
                {
                    if (row[j].End <= row[i].Start) continue;
                    var pair = (Math.Min(row[i].Field, row[j].Field), Math.Max(row[i].Field, row[j].Field));
                    if (pair.Item1 == pair.Item2 || !reported.Add(pair)) continue;
                    problems.Add(new MapProblem(
                        $"Fields '{all[pair.Item1].Field.Name}' and '{all[pair.Item2].Field.Name}' overlap.",
                        new PixelPoint(row[i].Start, y)));
                }
            }
        }
    }

    private static void CheckEntranceDistance(Entrance entrance, FieldLayer fields, RoadNetwork roads, double metresPerPixel, double maxGapPx, List<MapProblem> problems)
    {
        var pixels = FieldOf(fields, entrance.Field);
        if (pixels is null || pixels.IsEmpty) return;
        var name = FieldName(fields, entrance.Field);

        switch (entrance)
        {
            case PointEntrance point:
            {
                var segments = roads.SegmentsAtNode(point.Node);
                if (segments.Count == 0) return;
                var position = roads.Node(point.Node).Position;
                var halfWidthPx = segments.Max(s => s.WidthMetres) / 2 / metresPerPixel;
                var gapPx = DistanceToPixels(pixels, position.X, position.Y) - halfWidthPx;
                if (gapPx > maxGapPx) problems.Add(TooFar(name, gapPx, maxGapPx, metresPerPixel, position));
                break;
            }
            case SectionEntrance section:
            {
                var path = ChainPath.Resolve(roads, section)!;
                var startPx = section.StartMetres / metresPerPixel;
                var endPx = section.EndMetres / metresPerPixel;
                if (endPx > path.LengthPx * (1 + 1e-9))
                {
                    problems.Add(new MapProblem(string.Create(Inv,
                        $"An entrance to {name} runs past the end of its road ({section.EndMetres:0} m along a road {path.LengthPx * metresPerPixel:0} m long)."),
                        EndOf(path)));
                    return;
                }
                var worst = double.NegativeInfinity;
                (double X, double Y) worstAt = default;
                foreach (var sample in path.Samples(startPx, endPx))
                {
                    var gapPx = DistanceToPixels(pixels, sample.X, sample.Y) - sample.Segment.WidthMetres / 2 / metresPerPixel;
                    if (gapPx <= worst) continue;
                    worst = gapPx;
                    worstAt = (sample.X, sample.Y);
                }
                if (worst > maxGapPx)
                    problems.Add(TooFar(name, worst, maxGapPx, metresPerPixel, new PixelPoint((int)Math.Round(worstAt.X), (int)Math.Round(worstAt.Y))));
                break;
            }
        }
    }

    private static PixelPoint EndOf(ChainPath path)
    {
        var (x, y, _) = path.PointAt(path.LengthPx);
        return new PixelPoint((int)Math.Round(x), (int)Math.Round(y));
    }

    private static MapProblem TooFar(string fieldName, double gapPx, double maxGapPx, double metresPerPixel, PixelPoint at) =>
        new(string.Create(Inv, $"An entrance to {fieldName} is {gapPx * metresPerPixel:0.#} m from the field; at most {maxGapPx * metresPerPixel:0.#} m is allowed."), at);

    /// <summary>Distance from a point to the nearest edge of the pixels, approximated as the distance to the nearest pixel centre less half a pixel.</summary>
    internal static double DistanceToPixels(PixelSpans pixels, double x, double y)
    {
        var best = double.PositiveInfinity;
        for (var row = pixels.Top; row < pixels.Bottom; row++)
        {
            var dy = row + 0.5 - y;
            if (dy * dy >= best) continue;
            var runs = pixels.Row(row);
            for (var i = 0; i < runs.Length; i += 2)
            {
                var dx = Math.Clamp(x, runs[i] + 0.5, runs[i + 1] - 0.5) - x;
                best = Math.Min(best, dx * dx + dy * dy);
            }
        }
        return Math.Max(0, Math.Sqrt(best) - 0.5);
    }

    internal static PixelSpans? FieldOf(FieldLayer fields, FieldId id) => fields.Fields.FirstOrDefault(f => f.Field.Id == id)?.Pixels;

    private static string FieldName(FieldLayer fields, FieldId id) =>
        fields.Fields.FirstOrDefault(f => f.Field.Id == id) is { } f ? $"field '{f.Field.Name}'" : id.ToString();
}
