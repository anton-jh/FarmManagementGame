using System.Numerics;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Core.Routing;

/// <summary>
/// Everything vehicles can drive on: the roads connected to a farmyard, the fields' ground, and where they meet (02,
/// Access). The ground is divided into cells of connected pixels: small ones near the fields' edges, where vehicles
/// mostly drive, and bigger ones inside. Two cells connect exactly when their pixels touch, so the graph reaches a
/// pixel when a vehicle can. Doesn't change during a game and can be shared between threads.
/// </summary>
public sealed class TravelGraph
{
    private const int TileSizePx = 8;

    /// <summary>A square of this many tiles each way is a single cell if all of it lies inside one field, and all or none of it on the headland. The biggest that fits counts.</summary>
    private static readonly int[] BlockSizesTiles = [LargestBlockTiles, 2];

    private const int LargestBlockTiles = 4;

    /// <summary>Every cell lies inside one square of this many pixels, on a grid of such squares.</summary>
    internal const int LargestCellPx = LargestBlockTiles * TileSizePx;

    private const ulong LeftColumn = 0x0101010101010101;
    private const ulong RightColumn = LeftColumn << 7;

    /// <summary>A stretch of road between two nodes. Its direction is a unit vector.</summary>
    internal readonly record struct RoadStretch(RoadSegmentId Id, int From, int To, double FromX, double FromY, double DirectionX, double DirectionY, double LengthPx);

    /// <summary>A place on a segment where the road goes on (its nodes) or a vehicle can turn into a field.</summary>
    internal readonly record struct RoadStop(double DistancePx, int Vertex);

    /// <summary>Where a road meets a field: a spot on a segment and the ground cell it leads to, entered at a pixel.</summary>
    internal readonly record struct Access(int Segment, double DistancePx, int Cell, int X, int Y);

    /// <summary>Connected pixels of one field. The pixel (X, Y) near the middle stands for all of them when routes are compared.</summary>
    internal readonly record struct Cell(int Field, int X, int Y, bool IsHeadland);

    /// <summary>A cell's neighbour and the distance between the pixels that stand for them.</summary>
    internal readonly record struct Neighbour(int Cell, double LengthPx);

    /// <summary>The connected pixels of one field inside one tile.</summary>
    /// <param name="Pixels">Row by row from the lowest bit.</param>
    private readonly record struct Patch(int Tile, int Field, ulong Pixels, int X, int Y, bool IsHeadland);

    /// <summary>A square of tiles, with its first column and row.</summary>
    private readonly record struct Block(int Column, int Row, int SizeTiles);

    private readonly int _tileColumns;
    private readonly int _tileRows;
    private readonly Patch[] _patches; // By tile.
    private readonly int[] _tileStart; // Tile t's patches are _patches[_tileStart[t] .. _tileStart[t + 1]).
    private readonly int[] _cellOfPatch;
    private readonly int[] _accessStart;
    private readonly int[] _accessesByCell;
    private readonly int[] _neighbourStart; // Cell c's neighbours are _neighbours[_neighbourStart[c] .. _neighbourStart[c + 1]).
    private readonly Neighbour[] _neighbours;
    private readonly PixelSpans[] _ground;
    private readonly Dictionary<FieldId, int> _fieldIndex;
    private readonly FieldId[] _fieldIds;
    private readonly Dictionary<RoadSegmentId, int> _segmentIndex;

    /// <summary>The map must be playable, so that everything a vehicle needs to reach can be reached.</summary>
    /// <param name="headlandMetres">How far from a field's edge its headland reaches.</param>
    public TravelGraph(CheckedMap map, double headlandMetres)
    {
        MetresPerPixel = map.ToWorld().MetresPerPixel;
        var (width, height) = (map.Fields.WidthPx, map.Fields.HeightPx);
        _tileColumns = (width + TileSizePx - 1) / TileSizePx;
        _tileRows = (height + TileSizePx - 1) / TileSizePx;
        _ground = AccessCheck.PassablePixels(map.Definition, map.Fields);
        _fieldIds = map.Fields.Fields.Select(f => f.Field.Id).ToArray();
        _fieldIndex = map.Fields.Fields.Select((f, i) => (f.Field.Id, i)).ToDictionary(p => p.Id, p => p.i);

        _patches = MakePatches(map.Fields, headlandMetres / MetresPerPixel);
        _tileStart = new int[_tileColumns * _tileRows + 1];
        foreach (var patch in _patches) _tileStart[patch.Tile + 1]++;
        for (var t = 1; t < _tileStart.Length; t++) _tileStart[t] += _tileStart[t - 1];
        (Cells, _cellOfPatch) = MakeCells();
        (_neighbourStart, _neighbours) = FindNeighbours();

        var roads = map.Definition.Roads();
        var connected = roads.NodesConnectedTo(map.Definition.Farmyards.Select(f => f.Node));
        var nodes = connected.OrderBy(n => n.Value).ToArray();
        NodeCount = nodes.Length;
        var nodeIndex = nodes.Select((n, i) => (n, i)).ToDictionary(p => p.n, p => p.i);
        var segments = roads.Segments.Where(s => connected.Contains(s.From)).ToArray();
        Segments = segments.Select(s => Stretch(roads, nodeIndex, s)).ToArray();
        _segmentIndex = Segments.Select((s, i) => (s.Id, i)).ToDictionary(p => p.Id, p => p.i);
        SegmentsAtNode = new int[NodeCount][];
        for (var n = 0; n < NodeCount; n++) SegmentsAtNode[n] = Enumerable.Range(0, Segments.Length).Where(s => Segments[s].From == n || Segments[s].To == n).ToArray();
        YardNode = nodeIndex[map.Definition.Farmyards[0].Node];
        var (yardSegment, yardDistancePx) = StopAtNode(YardNode);
        Yard = RoadAt(yardSegment, yardDistancePx);

        Accesses = FindAccesses(map.Definition, roads, segments, nodeIndex, width, height);
        Stops = Segments.Select((s, i) => StopsOn(s, i)).ToArray();
        Positions =
        [
            .. nodes.Select(n => roads.Node(n).Position).Select(p => ((double)p.X, (double)p.Y)),
            .. Accesses.Select(a => PointOn(a.Segment, a.DistancePx)),
            .. Cells.Select(c => (c.X + 0.5, c.Y + 0.5)),
        ];
        (_accessStart, _accessesByCell) = SortAccesses();
    }

    internal double MetresPerPixel { get; }

    internal RoadStretch[] Segments { get; }

    /// <summary>Everything that matters along each segment, from its From node.</summary>
    internal RoadStop[][] Stops { get; }

    internal int NodeCount { get; }

    internal int[][] SegmentsAtNode { get; }

    internal Access[] Accesses { get; }

    internal Cell[] Cells { get; }

    /// <summary>Where the first farmyard sits on the road.</summary>
    internal RoadPlace Yard { get; }

    /// <summary>The road node the first farmyard sits on.</summary>
    internal int YardNode { get; }

    // The graph's vertices are numbered: road nodes, then accesses, then cells.

    internal int VertexCount => Positions.Length;

    /// <summary>Where every vertex is, in map pixels.</summary>
    internal (double X, double Y)[] Positions { get; }

    internal int AccessVertex(int access) => NodeCount + access;

    internal int CellVertex(int cell) => NodeCount + Accesses.Length + cell;

    /// <summary>The access a vertex stands for, or -1 if it is something else.</summary>
    internal int AccessOf(int vertex) => vertex >= NodeCount && vertex < CellVertex(0) ? vertex - NodeCount : -1;

    /// <summary>The cell a vertex stands for, or -1 if it is something else.</summary>
    internal int CellOf(int vertex) => vertex >= CellVertex(0) ? vertex - CellVertex(0) : -1;

    /// <summary>Whether a vehicle can drive on any of the field. Boundaries may cover a tiny one completely.</summary>
    public bool HasGround(FieldId field) => !_ground[_fieldIndex[field]].IsEmpty;

    internal int FieldCount => _ground.Length;

    internal int FieldIndex(FieldId field) => _fieldIndex[field];

    internal FieldId FieldIdOf(int index) => _fieldIds[index];

    internal FieldId FieldAt(GroundPlace place) => FieldIdOf(Cells[CellAt(place.X, place.Y)].Field);

    /// <summary>The field's ground as a vehicle can drive on it.</summary>
    internal PixelSpans GroundOf(FieldId field) => _ground[_fieldIndex[field]];

    /// <summary>The nearest place on the field a vehicle can drive on.</summary>
    internal GroundPlace NearestGround(FieldId field, double x, double y)
    {
        var (px, py) = _ground[_fieldIndex[field]].NearestPixel(x, y);
        return new GroundPlace(px, py);
    }

    /// <summary>The cell a pixel is in, or -1 if vehicles can't drive there.</summary>
    internal int CellAt(int x, int y)
    {
        if (x < 0 || y < 0 || x >= _tileColumns * TileSizePx || y >= _tileRows * TileSizePx) return -1;
        var tile = y / TileSizePx * _tileColumns + x / TileSizePx;
        var bit = 1UL << (y % TileSizePx * TileSizePx + x % TileSizePx);
        for (var p = _tileStart[tile]; p < _tileStart[tile + 1]; p++)
            if ((_patches[p].Pixels & bit) != 0) return _cellOfPatch[p];
        return -1;
    }

    /// <summary>The cells whose pixels touch the cell's sides, in a fixed order.</summary>
    internal ReadOnlySpan<Neighbour> Neighbours(int cell) => _neighbours.AsSpan(_neighbourStart[cell], _neighbourStart[cell + 1] - _neighbourStart[cell]);

    /// <summary>The accesses that lead to a cell, by number.</summary>
    internal ReadOnlySpan<int> AccessesOf(int cell) => _accessesByCell.AsSpan(_accessStart[cell], _accessStart[cell + 1] - _accessStart[cell]);

    /// <summary>How far it is from an access's road by way of its pixel to the middle of its cell, in map pixels.</summary>
    internal double LengthOf(Access access)
    {
        var (roadX, roadY) = PointOn(access.Segment, access.DistancePx);
        var (cellX, cellY) = Positions[CellVertex(access.Cell)];
        return Distance(roadX, roadY, access.X + 0.5, access.Y + 0.5) + Distance(access.X + 0.5, access.Y + 0.5, cellX, cellY);
    }

    private static double Distance(double fromX, double fromY, double toX, double toY) => Math.Sqrt((toX - fromX) * (toX - fromX) + (toY - fromY) * (toY - fromY));

    /// <summary>A segment's index in <see cref="Segments"/>.</summary>
    internal int IndexOf(RoadSegmentId segment) => _segmentIndex[segment];

    internal RoadPlace RoadAt(int segment, double distancePx) => new(Segments[segment].Id, distancePx);

    internal RoadPlace PlaceOf(Access access) => RoadAt(access.Segment, access.DistancePx);

    /// <summary>Whether a vehicle can be at a place.</summary>
    internal bool Has(Place place) => place switch
    {
        RoadPlace road => _segmentIndex.TryGetValue(road.Segment, out var segment) && road.DistancePx >= 0 && road.DistancePx <= Segments[segment].LengthPx,
        GroundPlace ground => CellAt(ground.X, ground.Y) >= 0,
        _ => false,
    };

    internal (double X, double Y) PointOn(int segment, double distancePx)
    {
        var road = Segments[segment];
        return (road.FromX + road.DirectionX * distancePx, road.FromY + road.DirectionY * distancePx);
    }

    private (int[] Start, int[] Accesses) SortAccesses()
    {
        var start = new int[Cells.Length + 1];
        foreach (var access in Accesses) start[access.Cell + 1]++;
        for (var c = 1; c < start.Length; c++) start[c] += start[c - 1];
        return (start, [.. Enumerable.Range(0, Accesses.Length).OrderBy(a => Accesses[a].Cell).ThenBy(a => a)]);
    }

    private (int Segment, double DistancePx) StopAtNode(int node)
    {
        var segment = SegmentsAtNode[node][0];
        return (segment, Segments[segment].From == node ? 0 : Segments[segment].LengthPx);
    }

    /// <summary>The pixels and those beside, above and below them, within the tile.</summary>
    private static ulong Grow(ulong pixels) =>
        pixels | pixels << 8 | pixels >> 8 | (pixels & ~RightColumn) << 1 | (pixels & ~LeftColumn) >> 1;

    private Patch[] MakePatches(FieldLayer fields, double headlandPx)
    {
        var patches = new List<Patch>();
        for (var f = 0; f < _ground.Length; f++)
        {
            var tiles = new Dictionary<int, ulong>();
            var ground = _ground[f];
            for (var y = ground.Top; y < ground.Bottom; y++)
            {
                var row = ground.Row(y);
                for (var i = 0; i < row.Length; i += 2)
                for (var x = row[i]; x < row[i + 1]; x++)
                {
                    var tile = y / TileSizePx * _tileColumns + x / TileSizePx;
                    tiles[tile] = tiles.GetValueOrDefault(tile) | 1UL << (y % TileSizePx * TileSizePx + x % TileSizePx);
                }
            }
            foreach (var (tile, pixels) in tiles)
            {
                for (var left = pixels; left != 0;)
                {
                    var part = left & (~left + 1);
                    for (var grown = Grow(part) & left; grown != part; grown = Grow(part) & left) part = grown;
                    left &= ~part;
                    patches.Add(MakePatch(tile, f, part, fields.Fields[f].Pixels, headlandPx));
                }
            }
        }
        return patches.OrderBy(p => p.Tile).ThenBy(p => p.Field).ThenBy(p => BitOperations.TrailingZeroCount(p.Pixels)).ToArray();
    }

    private Patch MakePatch(int tile, int field, ulong pixels, PixelSpans fieldPixels, double headlandPx)
    {
        int count = 0, sumX = 0, sumY = 0;
        for (var left = pixels; left != 0; left &= left - 1)
        {
            var bit = BitOperations.TrailingZeroCount(left);
            count++;
            sumX += bit % TileSizePx;
            sumY += bit / TileSizePx;
        }
        // Whole numbers only: distances to the mean are compared multiplied by the count.
        int best = 0, bestDistance = int.MaxValue;
        for (var left = pixels; left != 0; left &= left - 1)
        {
            var bit = BitOperations.TrailingZeroCount(left);
            int dx = bit % TileSizePx * count - sumX, dy = bit / TileSizePx * count - sumY;
            if (dx * dx + dy * dy >= bestDistance) continue;
            bestDistance = dx * dx + dy * dy;
            best = bit;
        }
        var (tileRow, tileColumn) = Math.DivRem(tile, _tileColumns);
        int x = tileColumn * TileSizePx + best % TileSizePx, y = tileRow * TileSizePx + best / TileSizePx;

        var straight = (int)Math.Round(headlandPx);
        var diagonal = (int)Math.Round(headlandPx * Math.Sqrt(0.5));
        var isHeadland = false;
        foreach (var (dx, dy) in (ReadOnlySpan<(int, int)>)
                 [(straight, 0), (-straight, 0), (0, straight), (0, -straight), (diagonal, diagonal), (-diagonal, diagonal), (diagonal, -diagonal), (-diagonal, -diagonal)])
            isHeadland |= !fieldPixels.Contains(x + dx, y + dy);
        return new Patch(tile, field, pixels, x, y, isHeadland);
    }

    /// <summary>One cell for each patch, except that whole blocks inside a field share one.</summary>
    private (Cell[] Cells, int[] CellOfPatch) MakeCells()
    {
        var cells = new List<Cell>();
        var cellOfPatch = new int[_patches.Length];
        var cellOfBlock = new Dictionary<Block, int>();
        for (var p = 0; p < _patches.Length; p++)
        {
            var patch = _patches[p];
            var block = BlockOf(patch);
            if (block is { } known && cellOfBlock.TryGetValue(known, out var shared))
            {
                cellOfPatch[p] = shared;
                continue;
            }
            cellOfPatch[p] = cells.Count;
            if (block is { } whole)
            {
                cellOfBlock[whole] = cells.Count;
                var half = whole.SizeTiles * TileSizePx / 2;
                cells.Add(new Cell(patch.Field, whole.Column * TileSizePx + half, whole.Row * TileSizePx + half, patch.IsHeadland));
            }
            else cells.Add(new Cell(patch.Field, patch.X, patch.Y, patch.IsHeadland));
        }
        return ([.. cells], cellOfPatch);
    }

    /// <summary>The biggest block around a patch that can be a single cell, or null if there is none.</summary>
    private Block? BlockOf(Patch patch)
    {
        var (row, column) = Math.DivRem(patch.Tile, _tileColumns);
        foreach (var size in BlockSizesTiles)
            if (new Block(column / size * size, row / size * size, size) is var block && IsAllLike(block, patch)) return block;
        return null;
    }

    /// <summary>Whether every tile of a block is full of the patch's field, and on its headland or not just like the patch.</summary>
    private bool IsAllLike(Block block, Patch like)
    {
        if (block.Column + block.SizeTiles > _tileColumns || block.Row + block.SizeTiles > _tileRows) return false;
        for (var row = block.Row; row < block.Row + block.SizeTiles; row++)
        for (var column = block.Column; column < block.Column + block.SizeTiles; column++)
        {
            var tile = row * _tileColumns + column;
            if (_tileStart[tile + 1] - _tileStart[tile] != 1) return false;
            var patch = _patches[_tileStart[tile]];
            if (patch.Field != like.Field || patch.IsHeadland != like.IsHeadland || patch.Pixels != ulong.MaxValue) return false;
        }
        return true;
    }

    private (int[] Start, Neighbour[] Neighbours) FindNeighbours()
    {
        var pairs = new List<(int Cell, int Next)>();
        for (var p = 0; p < _patches.Length; p++)
        {
            var pixels = _patches[p].Pixels;
            var (row, column) = Math.DivRem(_patches[p].Tile, _tileColumns);
            AddTouching(p, column, row, Grow(pixels) & ~pixels);
            AddTouching(p, column - 1, row, (pixels & LeftColumn) << 7);
            AddTouching(p, column + 1, row, (pixels & RightColumn) >> 7);
            AddTouching(p, column, row - 1, pixels << 56);
            AddTouching(p, column, row + 1, pixels >> 56);
        }
        var start = new int[Cells.Length + 1];
        var neighbours = new List<Neighbour>();
        foreach (var (cell, next) in pairs.Distinct().Order())
        {
            double dx = Cells[next].X - Cells[cell].X, dy = Cells[next].Y - Cells[cell].Y;
            neighbours.Add(new Neighbour(next, Math.Sqrt(dx * dx + dy * dy)));
            start[cell + 1]++;
        }
        for (var c = 1; c < start.Length; c++) start[c] += start[c - 1];
        return (start, [.. neighbours]);

        void AddTouching(int patch, int tileColumn, int tileRow, ulong touching)
        {
            if (touching == 0 || tileColumn < 0 || tileRow < 0 || tileColumn >= _tileColumns || tileRow >= _tileRows) return;
            var tile = tileRow * _tileColumns + tileColumn;
            for (var q = _tileStart[tile]; q < _tileStart[tile + 1]; q++)
                if ((_patches[q].Pixels & touching) != 0 && _cellOfPatch[q] != _cellOfPatch[patch]) pairs.Add((_cellOfPatch[patch], _cellOfPatch[q]));
        }
    }

    private static RoadStretch Stretch(RoadNetwork roads, Dictionary<RoadNodeId, int> nodeIndex, RoadSegment segment)
    {
        PixelPoint from = roads.Node(segment.From).Position, to = roads.Node(segment.To).Position;
        double dx = to.X - from.X, dy = to.Y - from.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        return new RoadStretch(segment.Id, nodeIndex[segment.From], nodeIndex[segment.To], from.X, from.Y, length > 0 ? dx / length : 0, length > 0 ? dy / length : 0, length);
    }

    private Access[] FindAccesses(MapDefinition map, RoadNetwork roads, RoadSegment[] segments, Dictionary<RoadNodeId, int> nodeIndex, int width, int height)
    {
        var accesses = new List<Access>();

        // Implied access: a road running inside a field, once for each cell it passes.
        for (var s = 0; s < segments.Length; s++)
        {
            var road = LineRasteriser.Barrier([roads.Node(segments[s].From).Position, roads.Node(segments[s].To).Position], width, height);
            var ofCell = new Dictionary<int, Access>();
            for (var y = road.Top; y < road.Bottom; y++)
            {
                var row = road.Row(y);
                for (var i = 0; i < row.Length; i += 2)
                for (var x = row[i]; x < row[i + 1]; x++)
                {
                    if (CellAt(x, y) is var cell && cell < 0) continue;
                    var stretch = Segments[s];
                    var along = (x + 0.5 - stretch.FromX) * stretch.DirectionX + (y + 0.5 - stretch.FromY) * stretch.DirectionY;
                    var access = new Access(s, Math.Clamp(along, 0, stretch.LengthPx), cell, x, y);
                    if (!ofCell.TryGetValue(cell, out var known) || access.DistancePx < known.DistancePx) ofCell[cell] = access;
                }
            }
            accesses.AddRange(ofCell.Values);
        }

        // Explicit entrances lead to the field's nearest pixel, once for each cell a section reaches.
        foreach (var entrance in map.Entrances)
        {
            if (!HasGround(entrance.Field)) continue;
            switch (entrance)
            {
                case PointEntrance point when nodeIndex.TryGetValue(point.Node, out var node):
                    var (segmentAtNode, distanceAtNodePx) = StopAtNode(node);
                    accesses.Add(AccessFrom(segmentAtNode, distanceAtNodePx, entrance.Field));
                    break;
                case SectionEntrance section when _segmentIndex.ContainsKey(section.Segments[0]):
                    var reached = new HashSet<int>();
                    var path = ChainPath.Resolve(roads, section)!;
                    foreach (var (chainIndex, distancePx) in path.StopsBetween(section.StartMetres / MetresPerPixel, section.EndMetres / MetresPerPixel))
                    {
                        var segment = _segmentIndex[section.Segments[chainIndex]];
                        var isForward = segments[segment].From == path.Nodes[chainIndex].Id;
                        var access = AccessFrom(segment, isForward ? distancePx : Segments[segment].LengthPx - distancePx, entrance.Field);
                        if (reached.Add(access.Cell)) accesses.Add(access);
                    }
                    break;
            }
        }
        return accesses.OrderBy(a => a.Segment).ThenBy(a => a.DistancePx).ThenBy(a => a.Cell).ToArray();
    }

    private Access AccessFrom(int segment, double distancePx, FieldId field)
    {
        distancePx = Math.Clamp(distancePx, 0, Segments[segment].LengthPx);
        var (x, y) = PointOn(segment, distancePx);
        var ground = NearestGround(field, x, y);
        return new Access(segment, distancePx, CellAt(ground.X, ground.Y), ground.X, ground.Y);
    }

    private RoadStop[] StopsOn(RoadStretch segment, int index)
    {
        var stops = new List<RoadStop> { new(0, segment.From) };
        for (var a = 0; a < Accesses.Length; a++)
            if (Accesses[a].Segment == index) stops.Add(new RoadStop(Accesses[a].DistancePx, AccessVertex(a)));
        stops.Add(new RoadStop(segment.LengthPx, segment.To));
        return [.. stops];
    }
}
