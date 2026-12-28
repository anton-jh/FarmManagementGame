using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Tests;

/// <summary>Builders for map content in tests.</summary>
public static class TestMaps
{
    public static ValueList<PixelPoint> Ring(params (int X, int Y)[] points) => points.Select(p => new PixelPoint(p.X, p.Y)).ToValueList();

    /// <summary>The rectangle from (x0, y0) to (x1, y1), clockwise on screen.</summary>
    public static ValueList<PixelPoint> Rect(int x0, int y0, int x1, int y1) => Ring((x0, y0), (x1, y0), (x1, y1), (x0, y1));

    public static FieldPart Part(ValueList<PixelPoint> outer, params ValueList<PixelPoint>[] islands) => new(outer, islands.ToValueList());

    public static Field Field(int id, string name, params FieldPart[] parts) => new(new FieldId(id), name, parts.ToValueList());

    public static Field Field(int id, string name, ValueList<PixelPoint> outer) => Field(id, name, Part(outer));

    public static RoadNode Node(int id, int x, int y) => new(new RoadNodeId(id), new PixelPoint(x, y));

    public static RoadSegment Segment(int id, int from, int to) => new(new RoadSegmentId(id), new RoadNodeId(from), new RoadNodeId(to));

    public static Boundary Boundary(int id, params (int X, int Y)[] points) => new(new BoundaryId(id), Ring(points));

    /// <summary>A small square around (x, y), where its node is.</summary>
    public static Farmyard Farmyard(int id, string name, int node, int x, int y) =>
        new(new FarmyardId(id), name, new RoadNodeId(node), Rect(Math.Max(0, x - 5), Math.Max(0, y - 5), x + 5, y + 5));

    public static PointEntrance PointEntrance(int id, int field, int node) => new(new EntranceId(id), new FieldId(field), new RoadNodeId(node));

    public static SectionEntrance SectionEntrance(int id, int field, double startMetres, double endMetres, params int[] segments) =>
        new(new EntranceId(id), new FieldId(field), segments.Select(s => new RoadSegmentId(s)).ToValueList(), startMetres, endMetres);

    public static CheckedMap Check(MapDefinition definition, int widthPx, int heightPx) =>
        CheckedMap.Check(new MapHeader(definition, "test/map.json", "test/map.png", widthPx, heightPx));
}
