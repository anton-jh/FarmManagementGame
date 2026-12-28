using System.Globalization;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Core.Maps;

/// <summary>Something that stops a map from being played, in plain words, with where on the map it is if that is known.</summary>
public sealed record MapProblem(string Message, PixelPoint? Location);

/// <param name="Unreachable">Field pixels a vehicle can't reach from a farmyard; empty when access wasn't worked out (no scale).</param>
public sealed record MapCheckResult(IReadOnlyList<MapProblem> Problems, PixelSpans Unreachable);

/// <summary>
/// Finds what makes a valid map unplayable: no scale, no farmyard, broken fields or farmyards, entrances off their road, and
/// fields a vehicle can't reach from a farmyard.
/// <para>
/// Access rules (02-world-and-map): from a road into a field only through an entrance, or where the road's centre
/// line touches the field; from a field into another wherever they share an edge. A boundary blocks the implied access
/// where it lies, but not an entrance. Roads count only if they connect to a farmyard.
/// </para>
/// </summary>
public static class MapCheck
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <param name="fields">The map's fields, already worked out.</param>
    public static MapCheckResult Run(MapDefinition map, FieldLayer fields)
    {
        var widthPx = fields.WidthPx;
        var heightPx = fields.HeightPx;
        var problems = new List<MapProblem>();
        var roads = map.Roads();

        if (map.MetresPerPixel is null) problems.Add(new MapProblem("The map's scale isn't set.", null));
        if (map.Farmyards.Count == 0) problems.Add(new MapProblem("The map has no farmyard.", null));
        foreach (var farmyard in map.Farmyards) CheckFarmyard(farmyard, roads, widthPx, heightPx, problems);

        CheckFields(fields, problems);
        CheckOverlaps(fields, problems);

        foreach (var entrance in map.Entrances)
            if (entrance is PointEntrance point && roads.SegmentsAtNode(point.Node).Count == 0)
                problems.Add(new MapProblem($"An entrance to {FieldName(fields, entrance.Field)} isn't on a road.", roads.Node(point.Node).Position));

        // Everything below measures in metres.
        if (map.MetresPerPixel is not { } metresPerPixel) return new MapCheckResult(problems, PixelSpans.Empty);

        foreach (var section in map.Entrances.OfType<SectionEntrance>()) CheckSectionEnd(section, fields, roads, metresPerPixel, problems);

        var unreachable = new AccessCheck(map, fields, roads, widthPx, heightPx, metresPerPixel).Run(problems);
        return new MapCheckResult(problems, unreachable);
    }

    private static void CheckFarmyard(Farmyard farmyard, RoadNetwork roads, int widthPx, int heightPx, List<MapProblem> problems)
    {
        var area = new FarmyardArea(farmyard, roads, widthPx, heightPx);
        var at = area.Position;
        if (roads.SegmentsAtNode(farmyard.Node).Count == 0) problems.Add(new MapProblem($"Farmyard '{farmyard.Name}' isn't on a road.", at));
        if (RingChecks.FindSelfIntersection(farmyard.Outline) is { } crossing) problems.Add(new MapProblem($"The edge of farmyard '{farmyard.Name}' crosses itself.", crossing));
        else if (!area.Contains(at.X, at.Y)) problems.Add(new MapProblem($"The end of its road isn't inside farmyard '{farmyard.Name}'.", at));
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

    private static void CheckSectionEnd(SectionEntrance section, FieldLayer fields, RoadNetwork roads, double metresPerPixel, List<MapProblem> problems)
    {
        var path = ChainPath.Resolve(roads, section)!;
        if (section.EndMetres / metresPerPixel <= path.LengthPx * (1 + 1e-9)) return;
        problems.Add(new MapProblem(string.Create(Inv,
            $"An entrance to {FieldName(fields, section.Field)} runs past the end of its road ({section.EndMetres:0} m along a road {path.LengthPx * metresPerPixel:0} m long)."),
            EndOf(path)));
    }

    private static PixelPoint EndOf(ChainPath path)
    {
        var (x, y) = path.PointAt(path.LengthPx);
        return new PixelPoint((int)Math.Round(x), (int)Math.Round(y));
    }

    private static string FieldName(FieldLayer fields, FieldId id) =>
        fields.Fields.FirstOrDefault(f => f.Field.Id == id) is { } f ? $"field '{f.Field.Name}'" : id.ToString();
}
