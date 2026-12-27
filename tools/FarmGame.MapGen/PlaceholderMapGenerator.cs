namespace FarmGame.MapGen;

/// <summary>
/// Procedural "satellite photo" of farmland: warped field grid with crops, headlands, tramlines,
/// hedgerows, woodland, a river, roads, tracks and a farmyard, on rolling ground. Purely for testing the map pipeline;
/// nothing here is used by the game at runtime.
/// </summary>
internal sealed class PlaceholderMapGenerator(int size, int seed)
{
    internal enum Kind { Wheat, Barley, YoungCereal, Rapeseed, Ploughed, Tilled, Stubble, GrassLey, Maize, Pasture, Forest }

    internal sealed record Cell(Kind Kind, Rgb Colour, bool WorkAlongX, bool TopHedge);

    /// <summary>A column of the field grid in warped space: cell i spans RowEdges[i] to RowEdges[i + 1].</summary>
    internal sealed record Column(float Start, float End, bool LeftHedge, bool LeftTrack, float[] RowEdges, Cell[] Cells);

    internal readonly record struct Rgb(float R, float G, float B)
    {
        public static Rgb operator *(Rgb c, float k) => new(c.R * k, c.G * k, c.B * k);
        public static Rgb Lerp(Rgb a, Rgb b, float t) => new(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
    }

    internal sealed record Building(int X, int Y, int W, int H, Rgb Roof);

    private static readonly (Kind Kind, int Weight, Rgb Colour)[] KindTable =
    [
        (Kind.Wheat, 18, new Rgb(196, 172, 96)),
        (Kind.Barley, 10, new Rgb(212, 194, 124)),
        (Kind.YoungCereal, 12, new Rgb(98, 132, 58)),
        (Kind.Rapeseed, 7, new Rgb(222, 204, 48)),
        (Kind.Ploughed, 10, new Rgb(104, 82, 60)),
        (Kind.Tilled, 6, new Rgb(146, 118, 86)),
        (Kind.Stubble, 8, new Rgb(186, 168, 122)),
        (Kind.GrassLey, 12, new Rgb(82, 124, 52)),
        (Kind.Maize, 7, new Rgb(68, 104, 46)),
        (Kind.Pasture, 6, new Rgb(108, 132, 66)),
        (Kind.Forest, 8, new Rgb(42, 66, 36)),
    ];

    private const int ColumnsPerSideRoad = 3;

    /// <summary>The farmyard lies beside the first side road after this share of the map's width.</summary>
    private const float YardShareOfWidth = 0.33f;

    private const float SideRoadHalfWidthPx = 3.5f;
    private const float SideRoadMarginPx = 100;

    private static readonly Rgb Margin = new(104, 126, 70);
    private static readonly Rgb Canopy = new(40, 64, 34);
    private static readonly Rgb Water = new(44, 66, 74);
    private static readonly Rgb Asphalt = new(88, 89, 92);
    private static readonly Rgb Verge = new(128, 136, 98);
    private static readonly Rgb TrackSoil = new(150, 136, 110);
    private static readonly Rgb Gravel = new(152, 147, 136);

    private readonly Random _random = new(seed);
    private Column[] _columns = [];
    private Building[] _buildings = [];
    private (int X0, int Y0, int X1, int Y1) _yard;
    private int _firstSideRoad;

    public byte[] Generate()
    {
        BuildFields();
        BuildFarmyard();

        var rgb = new byte[size * size * 3];
        Parallel.For(0, size, y =>
        {
            var row = y * size * 3;
            for (var x = 0; x < size; x++)
            {
                var c = Shade(x, y);
                var grain = (int)(Hash(x, y, seed ^ 0x5bd1) % 5) - 2;
                rgb[row + x * 3 + 0] = ToByte(c.R + grain);
                rgb[row + x * 3 + 1] = ToByte(c.G + grain);
                rgb[row + x * 3 + 2] = ToByte(c.B + grain);
            }
        });
        return rgb;
    }

    // ---------------------------------------------------------------- layout

    private void BuildFields()
    {
        var columns = new List<Column>();
        var x = -300f;
        while (x < size + 300)
        {
            var width = _random.Next(220, 520);
            var rows = new List<float> { -300f };
            while (rows[^1] < size + 300) rows.Add(rows[^1] + _random.Next(180, 480));

            var cells = new Cell[rows.Count - 1];
            for (var i = 0; i < cells.Length; i++)
            {
                var (kind, colour) = PickKind();
                colour *= 0.92f + (float)_random.NextDouble() * 0.16f;
                cells[i] = new Cell(kind, colour, _random.Next(2) == 0, _random.NextDouble() < 0.55);
            }

            columns.Add(new Column(x, x + width, _random.NextDouble() < 0.6, _random.NextDouble() < 0.25, rows.ToArray(), cells));
            x += width;
        }

        _columns = columns.ToArray();
        // One of the side roads is near the farmyard.
        _firstSideRoad = FirstColumnAfter(YardShareOfWidth) % ColumnsPerSideRoad;
        // No hedge or track on a road, so the fields on both sides can be entered from it.
        for (var c = 0; c < _columns.Length; c++)
            if (HasSideRoad(c)) _columns[c] = _columns[c] with { LeftHedge = false, LeftTrack = false };
    }

    /// <summary>The first column that starts after this share of the map's width.</summary>
    private int FirstColumnAfter(float share) => Array.FindIndex(_columns, c => c.Start > size * share);

    private (Kind, Rgb) PickKind()
    {
        var roll = _random.Next(KindTable.Sum(k => k.Weight));
        foreach (var (kind, weight, colour) in KindTable)
        {
            if (roll < weight) return (kind, colour);
            roll -= weight;
        }
        return (KindTable[0].Kind, KindTable[0].Colour);
    }

    private void BuildFarmyard()
    {
        // Beside a side road; grid lines wander by up to 70 px.
        var cx = (int)_columns[FirstColumnAfter(YardShareOfWidth)].Start + 220;
        var cy = (int)MainRoadY(cx) + 140;
        _yard = (cx - 140, cy - 95, cx + 140, cy + 95);

        Rgb[] roofs = [new(72, 74, 78), new(132, 72, 56), new(176, 179, 182), new(110, 112, 104)];
        var buildings = new List<Building>();
        for (var attempt = 0; buildings.Count < 8 && attempt < 200; attempt++)
        {
            var w = _random.Next(24, 80);
            var h = _random.Next(16, 44);
            if (_random.Next(2) == 0) (w, h) = (h, w);
            var bx = _random.Next(_yard.X0 + 10, _yard.X1 - 10 - w);
            var by = _random.Next(_yard.Y0 + 10, _yard.Y1 - 10 - h);
            var overlaps = buildings.Any(b => bx < b.X + b.W + 8 && b.X < bx + w + 8 && by < b.Y + b.H + 8 && b.Y < by + h + 8);
            if (!overlaps) buildings.Add(new Building(bx, by, w, h, roofs[_random.Next(roofs.Length)]));
        }
        _buildings = buildings.ToArray();
    }

    // ---------------------------------------------------------------- shading

    private Rgb Shade(int x, int y)
    {
        // Main road and its verge win over everything.
        var roadDist = MathF.Abs(y - MainRoadY(x)) / MathF.Sqrt(1 + Sq(MainRoadSlope(x)));
        if (roadDist < 4.5f) return Asphalt * (MathF.Abs(roadDist) < 0.5f && (x / 6) % 2 == 0 ? 1.9f : 1f);
        if (roadDist < MainRoadCorridorHalfWidthPx) return Verge;

        // Farmyard: buildings, silos, gravel, access track to the road.
        if (InYard(x, y, out var yardColour)) return yardColour;
        var yardCx = (_yard.X0 + _yard.X1) / 2;
        if (Math.Abs(x - yardCx) < 3 && y < _yard.Y0 && y > MainRoadY(x)) return Gravel;

        // River with tree-lined banks.
        var riverDist = MathF.Abs(x - RiverX(y)) / MathF.Sqrt(1 + Sq(RiverSlope(y)));
        if (riverDist < RiverHalfWidthPx)
            return Water * (0.85f + 0.15f * riverDist / RiverHalfWidthPx + 0.06f * Fbm(x / 40f, y / 40f, 2, 7));
        var bank = RiverHalfWidthPx + 4f + 9f * Fbm(x / 30f, y / 30f, 2, 8);
        if (riverDist < bank && CanopyAt(x, y) > 0.42f) return TreeShade(x, y);

        // Field grid in warped space.
        var (wx, wy) = Warp(x, y);

        var ci = FindColumn(wx);
        var col = _columns[ci];
        var ri = FindRow(col.RowEdges, wy);
        var field = col.Cells[ri];

        var dLeft = wx - col.Start;
        var dRight = col.End - wx;
        var dTop = wy - col.RowEdges[ri];
        var dBottom = col.RowEdges[ri + 1] - wy;

        // Side roads along some column boundaries; farm tracks along others.
        if ((HasSideRoad(ci) && dLeft < SideRoadHalfWidthPx) || (HasSideRoad(ci + 1) && dRight < SideRoadHalfWidthPx)) return Asphalt;
        if (col.LeftTrack && dLeft < 3f) return TrackSoil * (dLeft is > 0.6f and < 1.6f ? 0.86f : 1f);

        // Hedges and grass margins on boundaries.
        var leftHedge = col.LeftHedge;
        var rightHedge = ci + 1 < _columns.Length && _columns[ci + 1].LeftHedge;
        var topHedge = field.TopHedge;
        var bottomHedge = ri + 1 < col.Cells.Length && col.Cells[ri + 1].TopHedge;

        var hedgeReach = 3f + 5f * Fbm(x / 12f, y / 12f, 2, 9);
        if ((leftHedge && dLeft < hedgeReach) || (rightHedge && dRight < hedgeReach) ||
            (topHedge && dTop < hedgeReach) || (bottomHedge && dBottom < hedgeReach))
        {
            if (CanopyAt(x, y) > 0.38f) return TreeShade(x, y);
        }

        var edge = MathF.Min(MathF.Min(dLeft, dRight), MathF.Min(dTop, dBottom));
        if (edge < 2.5f) return Margin * (0.92f + 0.1f * Fbm(x / 5f, y / 5f, 1, 10));

        return FieldShade(field, x, y, wx, wy, edge);
    }

    private Rgb FieldShade(Cell field, int x, int y, float wx, float wy, float edge)
    {
        var variability = 0.88f + 0.24f * Fbm(wx / 160f, wy / 160f, 3, 3);
        var c = field.Colour * variability;

        switch (field.Kind)
        {
            case Kind.Forest:
                return TreeShade(x, y);
            case Kind.Pasture:
                if (CanopyAt(x, y) > 0.78f) return TreeShade(x, y); // scattered trees
                return c * (0.9f + 0.2f * Fbm(x / 18f, y / 18f, 2, 11));
        }

        // Working direction: rows run along the field, but around the edge (headland) they follow the edge.
        const float headland = 14f;
        float across;
        if (edge < headland)
            across = edge;
        else
            across = field.WorkAlongX ? wy : wx;

        switch (field.Kind)
        {
            case Kind.Ploughed:
                c *= 1f + 0.12f * MathF.Sin(across * MathF.Tau / 3f);
                break;
            case Kind.Tilled:
                c *= 1f + 0.05f * MathF.Sin(across * MathF.Tau / 4f);
                break;
            case Kind.Stubble:
                // Swath lines left by the combine.
                c *= 1f + 0.07f * MathF.Sin(across * MathF.Tau / 9f);
                break;
            case Kind.GrassLey:
                c = Rgb.Lerp(c, c * 1.15f, MathF.Sin(across * MathF.Tau / 12f) > 0 ? 1f : 0f); // mowing stripes
                break;
            case Kind.Maize:
                c *= 1f + 0.08f * MathF.Sin(across * MathF.Tau / 1.5f);
                break;
            default:
                c *= 1f + 0.03f * MathF.Sin(across * MathF.Tau / 2.5f);
                break;
        }

        // Tramlines in combinable crops: a pair of wheel tracks every 24 px.
        if (field.Kind is Kind.Wheat or Kind.Barley or Kind.YoungCereal or Kind.Rapeseed && edge >= headland)
        {
            var m = Mod(across, 24f);
            if (m < 0.9f || (m > 2f && m < 2.9f)) c *= 0.8f;
        }

        return c;
    }

    private bool InYard(int x, int y, out Rgb colour)
    {
        colour = default;
        if (x < _yard.X0 || x >= _yard.X1 || y < _yard.Y0 || y >= _yard.Y1) return false;

        foreach (var b in _buildings)
        {
            if (x < b.X || x >= b.X + b.W || y < b.Y || y >= b.Y + b.H) continue;
            // Pitched roof: the two halves catch the light differently.
            var lit = b.W >= b.H ? y < b.Y + b.H / 2 : x < b.X + b.W / 2;
            colour = b.Roof * (lit ? 1.08f : 0.86f);
            return true;
        }

        foreach (var (sx, sy) in Silos)
        {
            var r2 = Sq(x - sx) + Sq(y - sy);
            if (r2 < Sq(SiloRadiusPx)) { colour = new Rgb(196, 198, 200) * (1f - r2 / Sq(SiloRadiusPx) * 0.25f); return true; }
        }

        colour = Gravel * (0.9f + 0.15f * Fbm(x / 6f, y / 6f, 2, 12));
        return true;
    }

    private Rgb TreeShade(int x, int y)
    {
        var crowns = CanopyAt(x, y);
        // Light from the top-left: compare with a neighbour to get crown shading.
        var slope = crowns - CanopyAt(x + 2, y + 2);
        return Canopy * (0.65f + 0.7f * crowns + 2.2f * slope);
    }

    private float CanopyAt(int x, int y) => Fbm(x / 6f, y / 6f, 2, 5);

    // ---------------------------------------------------------------- curves

    /// <summary>Where a map pixel lands in the field grid's warped space; field cells are rectangles there.</summary>
    internal (float X, float Y) Warp(float x, float y) =>
        (x + (Fbm(x / 700f, y / 700f, 3, 1) - 0.5f) * 140f, y + (Fbm(x / 700f, y / 700f, 3, 2) - 0.5f) * 140f);

    internal int Size => size;
    internal IReadOnlyList<Column> Columns => _columns;

    /// <summary>Whether a road runs along the column's left edge. Lines close to the map's edges could leave the map.</summary>
    internal bool HasSideRoad(int column) =>
        column % ColumnsPerSideRoad == _firstSideRoad && column < _columns.Length && _columns[column].Start > SideRoadMarginPx && _columns[column].Start < size - SideRoadMarginPx;

    internal (int X0, int Y0, int X1, int Y1) Yard => _yard;

    internal IReadOnlyList<Building> Buildings => _buildings;

    internal const int SiloRadiusPx = 8;

    /// <summary>The centres of the grain silos in the yard.</summary>
    internal IEnumerable<(int X, int Y)> Silos => Enumerable.Range(0, 3).Select(i => (_yard.X1 - 22 - i * 20, _yard.Y0 + 20));

    internal const float RiverHalfWidthPx = 9f;

    /// <summary>
    /// Ground height in metres: broad hills with smaller swells, sinking to a valley along the river, with the river's
    /// bed cut into it and level ground under the farmyard. Call after <see cref="Generate"/>.
    /// </summary>
    internal float HeightMetres(float x, float y)
    {
        const float yardBlendPx = 80f;
        var outsideX = MathF.Max(0, MathF.Max(_yard.X0 - x, x - _yard.X1));
        var outsideY = MathF.Max(0, MathF.Max(_yard.Y0 - y, y - _yard.Y1));
        var towardsYard = 1 - Smooth(MathF.Sqrt(Sq(outsideX) + Sq(outsideY)) / yardBlendPx);
        var natural = NaturalHeightMetres(x, y);
        return natural + (NaturalHeightMetres((_yard.X0 + _yard.X1) / 2f, (_yard.Y0 + _yard.Y1) / 2f) - natural) * towardsYard;
    }

    private float NaturalHeightMetres(float x, float y)
    {
        var hills = 70f * Fbm(x / 1100f, y / 1100f, 2, 21) + 10f * Fbm(x / 260f, y / 260f, 2, 22);
        var riverDist = MathF.Abs(x - RiverX(y)) / MathF.Sqrt(1 + Sq(RiverSlope(y)));
        var valley = 0.25f + 0.75f * Smooth(riverDist / 700f);
        var bed = 4f * (1 - Smooth((riverDist - RiverHalfWidthPx) / 14f));
        return 6f + hills * valley - bed;
    }

    /// <summary>0 at or below 0, 1 at or above 1, easing in between.</summary>
    private static float Smooth(float t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>Half the width of the main road with its verges, in pixels.</summary>
    internal const float MainRoadCorridorHalfWidthPx = 7f;

    /// <summary>Half the width of the river with its wooded banks, at most, in pixels.</summary>
    internal const float RiverCorridorHalfWidthPx = 22f;

    internal float MainRoadY(float x) => size * 0.46f + 120f * MathF.Sin(x / 800f + 0.5f) + 40f * MathF.Sin(x / 270f);
    private float MainRoadSlope(float x) => 120f / 800f * MathF.Cos(x / 800f + 0.5f) + 40f / 270f * MathF.Cos(x / 270f);
    internal float RiverX(float y) => size * 0.72f + 160f * MathF.Sin(y / 610f) + 70f * MathF.Sin(y / 230f + 1.3f) + 30f * MathF.Sin(y / 97f + 0.4f);
    private float RiverSlope(float y) => 160f / 610f * MathF.Cos(y / 610f) + 70f / 230f * MathF.Cos(y / 230f + 1.3f) + 30f / 97f * MathF.Cos(y / 97f + 0.4f);

    // ---------------------------------------------------------------- lookup helpers

    private int FindColumn(float wx)
    {
        int lo = 0, hi = _columns.Length - 1;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (_columns[mid].Start <= wx) lo = mid; else hi = mid - 1;
        }
        return lo;
    }

    private static int FindRow(float[] edges, float wy)
    {
        int lo = 0, hi = edges.Length - 2;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (edges[mid] <= wy) lo = mid; else hi = mid - 1;
        }
        return lo;
    }

    // ---------------------------------------------------------------- noise

    private static uint Hash(int x, int y, int s)
    {
        var h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041);
        h = (h ^ (h >> 13)) * 1274126177u;
        return h ^ (h >> 16);
    }

    private float Lattice(int x, int y, int channel) => (Hash(x, y, seed * 31 + channel) & 0xFFFFFF) / (float)0xFFFFFF;

    private float ValueNoise(float x, float y, int channel)
    {
        var xi = (int)MathF.Floor(x);
        var yi = (int)MathF.Floor(y);
        var tx = x - xi;
        var ty = y - yi;
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);
        var a = Lattice(xi, yi, channel);
        var b = Lattice(xi + 1, yi, channel);
        var c = Lattice(xi, yi + 1, channel);
        var d = Lattice(xi + 1, yi + 1, channel);
        return a + (b - a) * tx + (c - a) * ty + (a - b - c + d) * tx * ty;
    }

    /// <summary>Fractal value noise in [0, 1].</summary>
    private float Fbm(float x, float y, int octaves, int channel)
    {
        float sum = 0, amplitude = 0.5f, norm = 0;
        for (var o = 0; o < octaves; o++)
        {
            sum += amplitude * ValueNoise(x, y, channel + o * 101);
            norm += amplitude;
            x *= 2.03f;
            y *= 2.03f;
            amplitude *= 0.5f;
        }
        return sum / norm;
    }

    private static float Sq(float v) => v * v;
    private static float Mod(float a, float m) => a - m * MathF.Floor(a / m);
    private static byte ToByte(float v) => (byte)Math.Clamp((int)MathF.Round(v), 0, 255);
}
