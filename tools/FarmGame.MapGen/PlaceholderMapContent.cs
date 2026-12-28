using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;

namespace FarmGame.MapGen;

/// <summary>
/// The placeholder map's content, traced from the generator's layout: a field per grid cell (split in two where the
/// main road crosses it), the main road and the side roads, the farmyard, hedges as boundaries, and section entrances
/// from the main road, plus woods, the river and the farm's buildings. Fields beside a side road can be entered
/// anywhere along it. Cells under the river, woods and farmyard aren't fields. The result is checked, and hedges are
/// opened until every field can be reached.
/// </summary>
internal sealed class PlaceholderMapContent
{
    /// <summary>Grid edges are traced with points this far apart in warped space.</summary>
    private const float SampleStepPx = 32f;

    private readonly PlaceholderMapGenerator _layout;
    private readonly int _size;

    // Each grid line as (position along it in warped space, map point), shared by every cell along it so
    // neighbouring fields get identical corners.
    private readonly Dictionary<int, List<(float W, PixelPoint P)>> _verticalLines = [];
    private readonly List<Part> _parts = [];
    private readonly List<Wood> _woods = [];

    /// <param name="TopEdge">Null when the part's top edge is the road.</param>
    /// <param name="AlongRoad">Where the part runs along the main road, as map x from and to; null if it doesn't.</param>
    private sealed record Part(Field Field, List<PixelPoint>? TopEdge, List<PixelPoint> LeftEdge, bool TopHedge, bool LeftHedge, (int FromX, int ToX)? AlongRoad);

    private PlaceholderMapContent(PlaceholderMapGenerator layout)
    {
        _layout = layout;
        _size = layout.Size;
    }

    /// <summary>Builds the content; call after <see cref="PlaceholderMapGenerator.Generate"/>.</summary>
    public static MapDefinition Build(PlaceholderMapGenerator layout, string name, string image, TextWriter log) =>
        new PlaceholderMapContent(layout).Build(name, image, log);

    private MapDefinition Build(string name, string image, TextWriter log)
    {
        var columns = _layout.Columns;
        for (var c = 0; c <= columns.Count; c++) _verticalLines[c] = TraceVerticalLine(c);

        for (var c = 0; c < columns.Count; c++)
        for (var r = 0; r < columns[c].Cells.Length; r++)
            AddCell(c, r);

        var (nodes, segments, mainRoad, yardNode) = BuildRoads();
        var definition = new MapDefinition
        {
            Name = name,
            Image = image,
            MetresPerPixel = 1.0,
            Fields = _parts.Select(p => p.Field).ToValueList(),
            RoadNodes = nodes.ToValueList(),
            RoadSegments = segments.ToValueList(),
            Farmyards = ValueList.Of(new Farmyard(new FarmyardId(1), "Home farm", yardNode, YardOutline())),
            Woods = _woods.ToValueList(),
            Watercourses = ValueList.Of(BuildRiver()),
            Buildings = BuildBuildings().ToValueList(),
        };
        definition = definition with
        {
            Entrances = BuildEntrances(definition, mainRoad).ToValueList(),
            Boundaries = BuildHedges().ToValueList(),
        };
        return OpenHedgesUntilReachable(definition, _size, log);
    }

    private ValueList<PixelPoint> YardOutline()
    {
        var (x0, y0, x1, y1) = _layout.Yard;
        return [new PixelPoint(x0, y0), new PixelPoint(x1, y0), new PixelPoint(x1, y1), new PixelPoint(x0, y1)];
    }

    // ---------------------------------------------------------------- fields

    /// <summary>Points along column line <paramref name="c"/> (the left edge of column c), at every sample step and every row edge on either side.</summary>
    private List<(float W, PixelPoint P)> TraceVerticalLine(int c)
    {
        var columns = _layout.Columns;
        var x = c < columns.Count ? columns[c].Start : columns[^1].End;
        var ws = new SortedSet<float>();
        var top = float.MaxValue;
        var bottom = float.MinValue;
        foreach (var column in new[] { c - 1, c }.Where(i => i >= 0 && i < columns.Count).Select(i => columns[i]))
        {
            foreach (var edge in column.RowEdges) ws.Add(edge);
            top = Math.Min(top, column.RowEdges[0]);
            bottom = Math.Max(bottom, column.RowEdges[^1]);
        }
        for (var w = MathF.Ceiling(top / SampleStepPx) * SampleStepPx; w < bottom; w += SampleStepPx) ws.Add(w);

        var points = ws.Select(w => (w, ToMap(x, w))).ToList();
        // The main road corridor's edges, where this line crosses them.
        foreach (var offset in new[] { -PlaceholderMapGenerator.MainRoadCorridorHalfWidthPx - 1, PlaceholderMapGenerator.MainRoadCorridorHalfWidthPx + 1 })
            if (Crossing(points, offset) is { } crossing) points.Insert(crossing.Index, (crossing.W, crossing.P));
        return points;
    }

    /// <summary>Where the line first passes <paramref name="offsetPx"/> from the main road's centre, and where that goes in the list.</summary>
    private (int Index, float W, PixelPoint P)? Crossing(List<(float W, PixelPoint P)> line, float offsetPx)
    {
        float Side(PixelPoint p) => p.Y - (_layout.MainRoadY(p.X) + offsetPx);
        for (var i = 1; i < line.Count; i++)
        {
            float a = Side(line[i - 1].P), b = Side(line[i].P);
            if (a >= 0 || b < 0) continue;
            var t = a / (a - b);
            var w = line[i - 1].W + (line[i].W - line[i - 1].W) * t;
            var p = new PixelPoint(
                (int)MathF.Round(line[i - 1].P.X + (line[i].P.X - line[i - 1].P.X) * t),
                (int)MathF.Round(line[i - 1].P.Y + (line[i].P.Y - line[i - 1].P.Y) * t));
            return (i, w, p);
        }
        return null;
    }

    private void AddCell(int c, int r)
    {
        var column = _layout.Columns[c];
        var cell = column.Cells[r];
        float top = column.RowEdges[r], bottom = column.RowEdges[r + 1];
        var left = Between(_verticalLines[c], top, bottom);
        var right = Between(_verticalLines[c + 1], top, bottom);
        var topEdge = TraceRowEdge(column, top);
        var bottomEdge = TraceRowEdge(column, bottom);

        if (cell.Kind == PlaceholderMapGenerator.Kind.Forest)
        {
            var ring = ClipToMap(Deduplicate([.. left, .. bottomEdge, .. Reversed(right), .. Reversed(topEdge)]));
            if (ring.Count >= 3) _woods.Add(new Wood(new WoodId(_woods.Count + 1), ring.ToValueList()));
            return;
        }

        var corridor = PlaceholderMapGenerator.MainRoadCorridorHalfWidthPx + 1;
        List<PixelPoint> outline = [.. left, .. bottomEdge, .. right, .. topEdge];
        if (outline.All(p => AboveRoad(p, -corridor)) || outline.All(p => BelowRoad(p, corridor)))
        {
            // Clear of the road. Left edge down, bottom edge east, right edge up, top edge west.
            AddPart(c, r, [.. left, .. bottomEdge, .. Reversed(right), .. Reversed(topEdge)], topEdge, left, alongRoad: null);
            return;
        }

        // The road crosses the cell: split it along the road's corridor, if the road runs through its sides.
        var north = PointsAbove(left, -corridor);
        var south = PointsBelow(left, corridor);
        var northRight = PointsAbove(right, -corridor);
        var southRight = PointsBelow(right, corridor);
        if (north.Count == 0 || south.Count == 0 || northRight.Count == 0 || southRight.Count == 0) return;
        if (topEdge.Any(p => !AboveRoad(p, -corridor)) || bottomEdge.Any(p => !BelowRoad(p, corridor))) return;

        // North of the road: down the left edge to the corridor, east along it, up the right edge, west along the top.
        AddPart(c, r, [.. north, .. RoadEdge(north[^1].X, northRight[^1].X, -corridor), .. Reversed(northRight), .. Reversed(topEdge)],
            topEdge, north, alongRoad: (north[^1].X, northRight[^1].X));
        // South of the road: down the left edge from the corridor, east along the bottom, up the right edge, west along the corridor.
        AddPart(c, r, [.. south, .. bottomEdge, .. Reversed(southRight), .. Reversed(RoadEdge(south[0].X, southRight[0].X, corridor))],
            null, south, alongRoad: (south[0].X, southRight[0].X));
    }

    private void AddPart(int c, int r, List<PixelPoint> ring, List<PixelPoint>? topEdge, List<PixelPoint> leftEdge, (int FromX, int ToX)? alongRoad)
    {
        var clipped = ClipToMap(Deduplicate(ring));
        if (clipped.Count < 3 || RingChecks.FindSelfIntersection(clipped) is not null) return;
        var pixels = FieldRasteriser.Rasterise(clipped, _size, _size);
        if (pixels.IsEmpty || TouchesRiverOrYard(pixels)) return;

        var id = _parts.Count + 1;
        var field = new Field(new FieldId(id), $"Field {id}", ValueList.Of(new FieldPart(clipped.ToValueList(), ValueList<ValueList<PixelPoint>>.Empty)));
        var cell = _layout.Columns[c].Cells[r];
        _parts.Add(new Part(field, topEdge, leftEdge, cell.TopHedge, _layout.Columns[c].LeftHedge, alongRoad));
    }

    private List<PixelPoint> TraceRowEdge(PlaceholderMapGenerator.Column column, float w)
    {
        var points = new List<PixelPoint> { ToMap(column.Start, w) };
        for (var x = MathF.Floor(column.Start / SampleStepPx + 1) * SampleStepPx; x < column.End; x += SampleStepPx) points.Add(ToMap(x, w));
        points.Add(ToMap(column.End, w));
        return points;
    }

    /// <summary>The main road corridor's edge from x0 to x1 (either way round), excluding both ends.</summary>
    private List<PixelPoint> RoadEdge(int x0, int x1, float offsetPx)
    {
        var points = new List<PixelPoint>();
        var (from, to) = (Math.Min(x0, x1), Math.Max(x0, x1));
        for (var x = (from / (int)SampleStepPx + 1) * (int)SampleStepPx; x < to; x += (int)SampleStepPx)
            points.Add(new PixelPoint(x, (int)MathF.Round(_layout.MainRoadY(x) + offsetPx)));
        if (x0 > x1) points.Reverse();
        return points;
    }

    private bool AboveRoad(PixelPoint p, float offsetPx) => p.Y <= _layout.MainRoadY(p.X) + offsetPx;
    private bool BelowRoad(PixelPoint p, float offsetPx) => p.Y >= _layout.MainRoadY(p.X) + offsetPx;
    private List<PixelPoint> PointsAbove(List<PixelPoint> edge, float offsetPx) => edge.TakeWhile(p => AboveRoad(p, offsetPx)).ToList();
    private List<PixelPoint> PointsBelow(List<PixelPoint> edge, float offsetPx) => edge.SkipWhile(p => !BelowRoad(p, offsetPx)).ToList();

    private bool TouchesRiverOrYard(PixelSpans pixels)
    {
        var yard = _layout.Yard;
        for (var y = pixels.Top; y < pixels.Bottom; y++)
        {
            var river = _layout.RiverX(y + 0.5f);
            var row = pixels.Row(y);
            for (var i = 0; i < row.Length; i += 2)
            {
                if (row[i] < river + PlaceholderMapGenerator.RiverCorridorHalfWidthPx && row[i + 1] > river - PlaceholderMapGenerator.RiverCorridorHalfWidthPx) return true;
                if (y >= yard.Y0 - 4 && y < yard.Y1 + 4 && row[i] < yard.X1 + 4 && row[i + 1] > yard.X0 - 4) return true;
            }
        }
        return false;
    }

    private static List<PixelPoint> Between(List<(float W, PixelPoint P)> line, float top, float bottom) =>
        line.Where(s => s.W >= top && s.W <= bottom).Select(s => s.P).ToList();

    private PixelPoint ToMap(float wx, float wy)
    {
        // The warp moves points by at most 70 px and varies slowly, so fixed-point iteration converges.
        float x = wx, y = wy;
        for (var i = 0; i < 30; i++)
        {
            var (warpedX, warpedY) = _layout.Warp(x, y);
            x += wx - warpedX;
            y += wy - warpedY;
        }
        return new PixelPoint((int)MathF.Round(x), (int)MathF.Round(y));
    }

    private static List<PixelPoint> Reversed(List<PixelPoint> points) => Enumerable.Reverse(points).ToList();

    private static List<PixelPoint> Deduplicate(List<PixelPoint> ring)
    {
        var result = new List<PixelPoint>();
        foreach (var p in ring)
            if (result.Count == 0 || result[^1] != p) result.Add(p);
        while (result.Count > 1 && result[0] == result[^1]) result.RemoveAt(result.Count - 1);
        return result;
    }

    /// <summary>
    /// Sutherland–Hodgman against the map's edges. Each crossing is worked out from the edge's ends in a fixed
    /// order, so two fields sharing an edge get the same crossing point.
    /// </summary>
    private List<PixelPoint> ClipToMap(List<PixelPoint> ring)
    {
        var result = ring;
        result = ClipSide(result, p => p.X >= 0, (a, b) => CrossX(a, b, 0));
        result = ClipSide(result, p => p.X <= _size, (a, b) => CrossX(a, b, _size));
        result = ClipSide(result, p => p.Y >= 0, (a, b) => CrossY(a, b, 0));
        result = ClipSide(result, p => p.Y <= _size, (a, b) => CrossY(a, b, _size));
        return Deduplicate(result);
    }

    private static List<PixelPoint> ClipSide(List<PixelPoint> ring, Func<PixelPoint, bool> inside, Func<PixelPoint, PixelPoint, PixelPoint> cross)
    {
        var output = new List<PixelPoint>();
        for (var i = 0; i < ring.Count; i++)
        {
            var current = ring[i];
            var previous = ring[(i + ring.Count - 1) % ring.Count];
            if (inside(current))
            {
                if (!inside(previous)) output.Add(cross(previous, current));
                output.Add(current);
            }
            else if (inside(previous))
            {
                output.Add(cross(previous, current));
            }
        }
        return output;
    }

    private static PixelPoint CrossX(PixelPoint a, PixelPoint b, int x)
    {
        if (a.X > b.X || (a.X == b.X && a.Y > b.Y)) (a, b) = (b, a);
        var t = (x - a.X) / (double)(b.X - a.X);
        return new PixelPoint(x, (int)Math.Round(a.Y + (b.Y - a.Y) * t));
    }

    private static PixelPoint CrossY(PixelPoint a, PixelPoint b, int y)
    {
        if (a.Y > b.Y || (a.Y == b.Y && a.X > b.X)) (a, b) = (b, a);
        var t = (y - a.Y) / (double)(b.Y - a.Y);
        return new PixelPoint((int)Math.Round(a.X + (b.X - a.X) * t), y);
    }

    // ---------------------------------------------------------------- scenery

    private Watercourse BuildRiver()
    {
        var points = new List<PixelPoint>();
        for (var y = 0; y < _size; y += (int)SampleStepPx) points.Add(new PixelPoint((int)MathF.Round(_layout.RiverX(y)), y));
        points.Add(new PixelPoint((int)MathF.Round(_layout.RiverX(_size)), _size));
        return new Watercourse(new WatercourseId(1), points.ToValueList(), 2 * PlaceholderMapGenerator.RiverHalfWidthPx);
    }

    private IEnumerable<Building> BuildBuildings()
    {
        var id = 0;
        foreach (var b in _layout.Buildings)
            yield return new Building(new BuildingId(++id), BuildingKind.Barn, new PixelPoint(b.X, b.Y), b.W, b.H, Math.Min(b.W, b.H) >= 30 ? 7 : 5);
        const int radius = PlaceholderMapGenerator.SiloRadiusPx;
        foreach (var (x, y) in _layout.Silos)
            yield return new Building(new BuildingId(++id), BuildingKind.Silo, new PixelPoint(x - radius, y - radius), 2 * radius, 2 * radius, 14);
    }

    // ---------------------------------------------------------------- roads

    private (List<RoadNode> Nodes, List<RoadSegment> Segments, List<RoadNodeId> MainRoad, RoadNodeId YardNode) BuildRoads()
    {
        var nodes = new List<RoadNode>();
        var segments = new List<RoadSegment>();

        RoadNodeId AddNode(PixelPoint p)
        {
            var id = new RoadNodeId(nodes.Count + 1);
            nodes.Add(new RoadNode(id, p));
            return id;
        }

        void Connect(IReadOnlyList<RoadNodeId> path)
        {
            for (var i = 1; i < path.Count; i++)
                segments.Add(new RoadSegment(new RoadSegmentId(segments.Count + 1), path[i - 1], path[i]));
        }

        PixelPoint OnMainRoad(int x) => new(x, (int)MathF.Round(_layout.MainRoadY(x)));

        // The side roads run along grid lines and meet the main road where they cross it.
        var sideRoads = Enumerable.Range(0, _layout.Columns.Count).Where(_layout.HasSideRoad)
            .Select(c => Deduplicate(_verticalLines[c].Select(s => s.P).Where(p => p.X >= 0 && p.X <= _size && p.Y >= 0 && p.Y <= _size).ToList()))
            .ToList();
        var junctionXs = sideRoads.Select(line => Crossing(line.Select(p => (0f, p)).ToList(), 0)!.Value.P.X).ToList();
        var yard = _layout.Yard;
        var yardX = (yard.X0 + yard.X1) / 2;

        var mainXs = new SortedSet<int>([0, _size, yardX, .. junctionXs]);
        for (var x = (int)SampleStepPx; x < _size; x += (int)SampleStepPx) mainXs.Add(x);
        var mainRoad = new List<RoadNodeId>();
        var nodeAt = new Dictionary<int, RoadNodeId>();
        foreach (var x in mainXs)
        {
            var id = AddNode(OnMainRoad(x));
            mainRoad.Add(id);
            nodeAt[x] = id;
        }
        Connect(mainRoad);

        foreach (var (line, junctionX) in sideRoads.Zip(junctionXs))
        {
            var junctionPoint = OnMainRoad(junctionX);
            var north = line.Where(p => p.Y < junctionPoint.Y - SampleStepPx / 2).Select(AddNode).ToList();
            var south = line.Where(p => p.Y > junctionPoint.Y + SampleStepPx / 2).Select(AddNode).ToList();
            Connect([.. north, nodeAt[junctionX], .. south]);
        }

        var yardNode = AddNode(new PixelPoint(yardX, (yard.Y0 + yard.Y1) / 2));
        Connect([nodeAt[yardX], yardNode]);
        return (nodes, segments, mainRoad, yardNode);
    }

    /// <summary>A section entrance from the main road along each field beside it.</summary>
    private IEnumerable<Entrance> BuildEntrances(MapDefinition definition, List<RoadNodeId> mainRoad)
    {
        var roads = definition.Roads();
        var entranceId = 0;
        foreach (var part in _parts)
        {
            if (part.AlongRoad is not var (fromX, toX)) continue;
            var chain = new List<RoadSegmentId>();
            for (var i = 1; i < mainRoad.Count; i++)
            {
                var a = roads.Node(mainRoad[i - 1]).Position;
                var b = roads.Node(mainRoad[i]).Position;
                if (a.X >= fromX && b.X <= toX)
                    chain.Add(roads.SegmentsAtNode(mainRoad[i]).First(s => s.From == mainRoad[i - 1] && s.To == mainRoad[i]).Id);
            }
            if (chain.Count == 0) continue;

            var probe = new SectionEntrance(new EntranceId(++entranceId), part.Field.Id, chain.ToValueList(), 0, 1);
            var length = ChainPath.Resolve(roads, probe)!.LengthPx * definition.MetresPerPixel!.Value;
            yield return probe with { EndMetres = length };
        }
    }

    private IEnumerable<Boundary> BuildHedges()
    {
        var id = 0;
        foreach (var part in _parts)
        {
            if (part.TopHedge && part.TopEdge is { } top && InsideMap(top) is { Count: >= 2 } topPoints)
                yield return new Boundary(new BoundaryId(++id), topPoints.ToValueList());
            if (part.LeftHedge && InsideMap(part.LeftEdge) is { Count: >= 2 } leftPoints)
                yield return new Boundary(new BoundaryId(++id), leftPoints.ToValueList());
        }
    }

    private List<PixelPoint> InsideMap(List<PixelPoint> points) =>
        points.Where(p => p.X >= 0 && p.X <= _size && p.Y >= 0 && p.Y <= _size).ToList();

    /// <summary>
    /// Removes the hedges around fields that can't be reached until every field can be. Fields that still can't
    /// be reached once no hedge is left around them are left out.
    /// </summary>
    private static MapDefinition OpenHedgesUntilReachable(MapDefinition definition, int size, TextWriter log)
    {
        while (true)
        {
            var map = CheckedMap.Check(new MapHeader(definition, "", "", size, size));
            if (map.IsPlayable) return definition;

            var stuck = map.Problems
                .Where(p => p.Message.Contains("can't be reached"))
                .Select(p => map.Fields.FieldAt(p.Location!.Value.X, p.Location.Value.Y)!)
                .ToList();
            if (stuck.Count < map.Problems.Count)
                throw new InvalidOperationException($"The placeholder map has a problem MapGen can't fix: {map.Problems.First(p => !p.Message.Contains("can't be reached")).Message}");

            var hedges = definition.Boundaries.Where(b => stuck.Any(f => Touches(b, f.Pixels))).ToHashSet();
            if (hedges.Count > 0)
            {
                log.WriteLine($"Opening {hedges.Count} hedges around {stuck.Count} fields that can't be reached.");
                definition = definition with { Boundaries = definition.Boundaries.Where(b => !hedges.Contains(b)).ToValueList() };
                continue;
            }

            var leftOut = stuck.Select(f => f.Field.Id).ToHashSet();
            log.WriteLine($"Leaving out {leftOut.Count} fields that nothing leads to.");
            definition = definition with
            {
                Fields = definition.Fields.Where(f => !leftOut.Contains(f.Id)).ToValueList(),
                Entrances = definition.Entrances.Where(e => !leftOut.Contains(e.Field)).ToValueList(),
            };
        }
    }

    private static bool Touches(Boundary boundary, PixelSpans pixels) =>
        boundary.Points.Max(p => p.X) >= pixels.Left - 1 && boundary.Points.Min(p => p.X) <= pixels.Right + 1 &&
        boundary.Points.Max(p => p.Y) >= pixels.Top - 1 && boundary.Points.Min(p => p.Y) <= pixels.Bottom + 1;
}
