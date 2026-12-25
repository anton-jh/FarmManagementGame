using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>A straight piece of a field outline, boundary or road, between two points.</summary>
public readonly record struct Edge(PixelPoint A, PixelPoint B);

/// <summary>An item under the cursor. <paramref name="Edge"/> is set when a line was hit rather than a point.</summary>
public sealed record Hit(MapItem Item, double DistancePx, Edge? Edge = null);

/// <summary>Finds what is under the cursor, in map pixels.</summary>
public static class Picking
{
    /// <summary>
    /// The best item within <paramref name="tolerancePx"/> of (x, y): a point (farmyard, entrance, road node, field
    /// corner, boundary point) before a line (entrance stretch, boundary, road, field edge), before the field
    /// under the cursor. Nearest first within each group; null if nothing is there.
    /// </summary>
    public static Hit? At(MapDefinition map, RoadNetwork roads, FieldLayer fields, double x, double y, double tolerancePx)
    {
        var point = Nearest(Points(map, roads), x, y, tolerancePx);
        if (point is not null) return point;
        var line = Nearest(Lines(map, roads), x, y, tolerancePx);
        if (line is not null) return line;
        return fields.FieldAt((int)Math.Floor(x), (int)Math.Floor(y)) is { } field ? new Hit(new FieldItem(field.Field.Id), 0) : null;
    }

    /// <summary>Distance from (x, y) to segment ab, and the nearest point on it.</summary>
    public static (double Distance, double X, double Y) ToSegment(double x, double y, PixelPoint a, PixelPoint b)
    {
        double abx = b.X - a.X, aby = b.Y - a.Y;
        var lengthSquared = abx * abx + aby * aby;
        var t = lengthSquared == 0 ? 0 : Math.Clamp(((x - a.X) * abx + (y - a.Y) * aby) / lengthSquared, 0, 1);
        double nx = a.X + abx * t, ny = a.Y + aby * t;
        return (Math.Sqrt((x - nx) * (x - nx) + (y - ny) * (y - ny)), nx, ny);
    }

    /// <summary>Selectable points, in the order that wins when two are equally near.</summary>
    private static IEnumerable<(MapItem Item, PixelPoint At)> Points(MapDefinition map, RoadNetwork roads)
    {
        foreach (var farmyard in map.Farmyards) yield return (new FarmyardItem(farmyard.Id), roads.Node(farmyard.Node).Position);
        foreach (var entrance in map.Entrances.OfType<PointEntrance>()) yield return (new EntranceItem(entrance.Id), roads.Node(entrance.Node).Position);
        foreach (var node in map.RoadNodes) yield return (new RoadNodeItem(node.Id), node.Position);
        foreach (var field in map.Fields)
        {
            var corners = new List<(MapItem, PixelPoint)>();
            PointEdits.ForEachRing(field, (part, ring, points) =>
            {
                for (var i = 0; i < points.Count; i++) corners.Add((new CornerItem(field.Id, part, ring, i), points[i]));
            });
            foreach (var corner in corners) yield return corner;
        }
        foreach (var boundary in map.Boundaries)
            for (var i = 0; i < boundary.Points.Count; i++) yield return (new BoundaryPointItem(boundary.Id, i), boundary.Points[i]);
    }

    /// <summary>Selectable lines, in the order that wins when two are equally near.</summary>
    private static IEnumerable<(MapItem Item, Edge Edge)> Lines(MapDefinition map, RoadNetwork roads)
    {
        if (map.MetresPerPixel is { } metresPerPixel)
            foreach (var section in map.Entrances.OfType<SectionEntrance>())
            {
                if (ChainPath.Resolve(roads, section) is not { } path) continue;
                var points = path.Polyline(section.StartMetres / metresPerPixel, section.EndMetres / metresPerPixel)
                    .Select(p => new PixelPoint((int)Math.Round(p.X), (int)Math.Round(p.Y))).ToList();
                for (var i = 0; i + 1 < points.Count; i++) yield return (new EntranceItem(section.Id), new Edge(points[i], points[i + 1]));
            }
        foreach (var boundary in map.Boundaries)
            for (var i = 0; i + 1 < boundary.Points.Count; i++) yield return (new BoundaryItem(boundary.Id), new Edge(boundary.Points[i], boundary.Points[i + 1]));
        foreach (var segment in roads.Segments)
            yield return (new RoadSegmentItem(segment.Id), new Edge(roads.Node(segment.From).Position, roads.Node(segment.To).Position));
        foreach (var field in map.Fields)
        {
            var edges = new List<Edge>();
            PointEdits.ForEachRing(field, (_, _, points) =>
            {
                for (var i = 0; i < points.Count; i++) edges.Add(new Edge(points[i], points[(i + 1) % points.Count]));
            });
            foreach (var edge in edges) yield return (new FieldItem(field.Id), edge);
        }
    }

    private static Hit? Nearest(IEnumerable<(MapItem Item, PixelPoint At)> points, double x, double y, double tolerancePx)
    {
        Hit? best = null;
        foreach (var (item, at) in points)
        {
            var distance = Math.Sqrt((at.X - x) * (at.X - x) + (at.Y - y) * (at.Y - y));
            if (distance <= tolerancePx && (best is null || distance < best.DistancePx)) best = new Hit(item, distance);
        }
        return best;
    }

    private static Hit? Nearest(IEnumerable<(MapItem Item, Edge Edge)> lines, double x, double y, double tolerancePx)
    {
        Hit? best = null;
        foreach (var (item, edge) in lines)
        {
            var (distance, _, _) = ToSegment(x, y, edge.A, edge.B);
            if (distance <= tolerancePx && (best is null || distance < best.DistancePx)) best = new Hit(item, distance, edge);
        }
        return best;
    }
}
