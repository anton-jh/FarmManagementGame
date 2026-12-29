using FarmGame.Core.Collections;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Routing;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Routing;

/// <summary>Compares the search with one that knows nothing about where the goal is and tries every way.</summary>
public sealed class RouteSearchTests
{
    private const int Width = 700, Height = 700, FieldPx = 200, FieldsDown = 3;

    private static readonly DrivingRules Rules = new(3, 4, new GroundWeights(1, 4, 1, 8, 8), 2.5, 12);

    /// <summary>Three columns of fields with slanted edges, each with a road beside it. Some fields are reached only across others.</summary>
    private static CheckedMap Map(Random random)
    {
        var fields = new List<Field>();
        var entrances = new List<Entrance>();
        foreach (var (left, roadSegment) in new[] { (30, 3), (250, 5), (470, 4) })
        {
            var (top, topRight) = (30, 30);
            for (var row = 0; row < FieldsDown; row++)
            {
                var id = fields.Count + 1;
                var (bottom, bottomRight) = (240 + row * 210 + random.Next(-30, 31), 240 + row * 210 + random.Next(-30, 31));
                fields.Add(Field(id, $"F{id}", Ring((left, top), (left + FieldPx, topRight), (left + FieldPx, bottomRight), (left, bottom))));
                if (row == 0 || random.Next(2) == 0) entrances.Add(SectionEntrance(id, id, 60 + row * 210, 120 + row * 210, roadSegment));
                (top, topRight) = (bottom, bottomRight);
            }
        }
        var definition = new MapDefinition
        {
            Name = "Test",
            Image = "map.png",
            MetresPerPixel = 1,
            Fields = fields.ToValueList(),
            RoadNodes = ValueList.Of(Node(1, 20, 20), Node(2, 680, 20), Node(3, 20, 690), Node(4, 680, 690), Node(5, 240, 20), Node(6, 240, 690)),
            RoadSegments = ValueList.Of(Segment(1, 1, 5), Segment(2, 5, 2), Segment(3, 1, 3), Segment(4, 2, 4), Segment(5, 5, 6)),
            Entrances = entrances.ToValueList(),
            Boundaries = ValueList<Boundary>.Empty,
            Farmyards = ValueList.Of(Farmyard(1, "Yard", 1, 20, 20)),
        };
        var map = Check(definition, Width, Height);
        Assert.Empty(map.Problems);
        return map;
    }

    [Fact]
    public void Finds_the_cheapest_way()
    {
        var random = new Random(4);
        for (var round = 0; round < 6; round++)
        {
            var map = Map(random);
            var ground = new GroundLayer(Width, Height);
            foreach (var field in map.Fields.Fields)
            {
                // Half worked, as while a job is going on.
                var cells = new FieldLines(field.Pixels, WorkDirection.For(field.Field), 1, Width).Cells;
                ground.Set(cells[..(cells.Length / 2)], (GroundCover)random.Next(1, 6));
                ground.Set(cells[(cells.Length / 2)..], (GroundCover)random.Next(1, 6));
            }
            var graph = new TravelGraph(map, Rules.HeadlandMetres);
            var search = new RouteSearch(graph, Rules, ground);
            var speeds = new DrivingSpeeds(random.Next(20, 50), random.Next(8, 20));
            var ways = Ways(graph, ground, speeds);

            for (var query = 0; query < 25; query++)
            {
                var start = random.Next(graph.VertexCount);
                var from = PlaceOf(graph, start);
                var costs = CheapestFrom(start, ways);
                var target = random.Next(graph.VertexCount);
                if (double.IsFinite(costs[target])) AssertCheapest(search.At(target));
                AssertCheapest(search.On(map.Fields.Fields[random.Next(map.Fields.Fields.Count)].Field.Id));
                var some = Enumerable.Range(0, random.Next(1, 20)).Select(_ => random.Next(graph.Cells.Length)).ToHashSet();
                if (some.Any(c => double.IsFinite(costs[graph.CellVertex(c)]))) AssertCheapest(search.OnAny(some));
                AssertCheapest(search.AnyRoad);
                // Vehicles mostly drive to ground.
                var spot = graph.CellVertex(random.Next(graph.Cells.Length));
                if (double.IsFinite(costs[spot])) AssertCheapest(search.At(spot));

                // Between two places on one field, without leaving it.
                var field = graph.Cells[graph.CellOf(spot)].Field;
                var other = Enumerable.Range(0, 50).Select(_ => graph.CellVertex(random.Next(graph.Cells.Length))).FirstOrDefault(v => graph.Cells[graph.CellOf(v)].Field == field, spot);
                var inside = ways.Select((next, v) => IsInside(v) ? next.Where(w => IsInside(w.To)).ToList() : []).ToArray();
                var within = search.FindWithinField((GroundPlace)PlaceOf(graph, spot), speeds, search.At(other));
                Assert.NotNull(within);
                Assert.All(within, v => Assert.True(IsInside(v)));
                Assert.Equal(CheapestFrom(spot, inside)[other], within.Zip(within.Skip(1), (a, b) => inside[a].Where(w => w.To == b).Min(w => w.Cost)).Sum(), 9);

                bool IsInside(int v) => graph.CellOf(v) is var c and >= 0 && graph.Cells[c].Field == field;

                void AssertCheapest(RouteSearch.Goal goal)
                {
                    var cheapest = Enumerable.Range(0, graph.VertexCount).Where(goal.Is).Min(v => costs[v]);
                    Assert.True(double.IsFinite(cheapest));
                    var found = search.Find(from, speeds, goal);
                    Assert.True(goal.Is(found[^1]));
                    // From a road, a way starts at one of the stops around the place.
                    var cost = costs[found[0]] + found.Zip(found.Skip(1), (a, b) => ways[a].Where(w => w.To == b).Min(w => w.Cost)).Sum();
                    Assert.Equal(cheapest, cost, 9);
                }
            }
        }
    }

    [Fact]
    public void Bigger_cells_are_whole_blocks_of_one_field()
    {
        var map = Map(new Random(4));
        var graph = new TravelGraph(map, Rules.HeadlandMetres);
        var pixels = new int[graph.Cells.Length];
        foreach (var field in map.Fields.Fields)
            for (var y = field.Pixels.Top; y < field.Pixels.Bottom; y++)
            for (var x = 0; x < Width; x++)
            {
                if (!field.Pixels.Contains(x, y) || graph.CellAt(x, y) is not (>= 0 and var cell)) continue;
                pixels[cell]++;
                Assert.Equal(graph.FieldIndex(field.Field.Id), graph.Cells[cell].Field);
            }
        // Single tiles, or parts of them, and both sizes of blocks.
        Assert.All(pixels, count => Assert.True(count is > 0 and <= 64 or 256 or 1024, $"A cell has {count} pixels."));
        Assert.Contains(256, pixels);
        Assert.Contains(1024, pixels);
        for (var c = 0; c < pixels.Length; c++) Assert.Equal(c, graph.CellAt(graph.Cells[c].X, graph.Cells[c].Y));
    }

    /// <summary>The search counts on this when it estimates what a way still costs at least.</summary>
    [Fact]
    public void No_step_is_shorter_than_the_straight_line()
    {
        var graph = new TravelGraph(Map(new Random(4)), Rules.HeadlandMetres);
        Assert.NotEmpty(graph.Accesses);
        for (var a = 0; a < graph.Accesses.Length; a++) AssertNotShorter(graph.LengthOf(graph.Accesses[a]), graph.AccessVertex(a), graph.CellVertex(graph.Accesses[a].Cell));
        for (var c = 0; c < graph.Cells.Length; c++)
            foreach (var (next, lengthPx) in graph.Neighbours(c)) AssertNotShorter(lengthPx, graph.CellVertex(c), graph.CellVertex(next));
        foreach (var stops in graph.Stops)
            for (var i = 1; i < stops.Length; i++) AssertNotShorter(stops[i].DistancePx - stops[i - 1].DistancePx, stops[i - 1].Vertex, stops[i].Vertex);

        void AssertNotShorter(double lengthPx, int from, int to)
        {
            var ((fromX, fromY), (toX, toY)) = (graph.Positions[from], graph.Positions[to]);
            Assert.InRange(lengthPx, Math.Sqrt(Math.Pow(toX - fromX, 2) + Math.Pow(toY - fromY, 2)) - 1e-9, double.PositiveInfinity);
        }
    }

    private static Place PlaceOf(TravelGraph graph, int vertex)
    {
        if (graph.CellOf(vertex) is var cell and >= 0) return new GroundPlace(graph.Cells[cell].X, graph.Cells[cell].Y);
        var segment = Array.FindIndex(graph.Stops, stops => stops.Any(s => s.Vertex == vertex));
        return new RoadPlace(segment, graph.Stops[segment].First(s => s.Vertex == vertex).DistancePx);
    }

    /// <summary>What it costs to go from each vertex straight to each of the ones next to it.</summary>
    private static List<(int To, double Cost)>[] Ways(TravelGraph graph, GroundLayer ground, DrivingSpeeds speeds)
    {
        var ways = Enumerable.Range(0, graph.VertexCount).Select(_ => new List<(int, double)>()).ToArray();
        void Add(int a, int b, double cost)
        {
            ways[a].Add((b, cost));
            ways[b].Add((a, cost));
        }
        double roadCost = 1 / speeds.RoadKmPerHour, fieldCost = Rules.FieldWeight / speeds.FieldKmPerHour;
        double WeightOf(TravelGraph.Cell cell) => (cell.IsHeadland ? 1 : Rules.AwayFromHeadlandWeight) * Rules.GroundWeights.Of(ground[cell.X, cell.Y]);

        foreach (var stops in graph.Stops)
            for (var i = 1; i < stops.Length; i++) Add(stops[i - 1].Vertex, stops[i].Vertex, (stops[i].DistancePx - stops[i - 1].DistancePx) * roadCost);
        for (var a = 0; a < graph.Accesses.Length; a++) Add(graph.AccessVertex(a), graph.CellVertex(graph.Accesses[a].Cell), graph.LengthOf(graph.Accesses[a]) * fieldCost);
        for (var c = 0; c < graph.Cells.Length; c++)
            foreach (var (next, lengthPx) in graph.Neighbours(c))
                if (next > c) Add(graph.CellVertex(c), graph.CellVertex(next), lengthPx * fieldCost * (WeightOf(graph.Cells[c]) + WeightOf(graph.Cells[next])) / 2);
        return ways;
    }

    private static double[] CheapestFrom(int start, List<(int To, double Cost)>[] ways)
    {
        var costs = new double[ways.Length];
        Array.Fill(costs, double.PositiveInfinity);
        costs[start] = 0;
        var open = new PriorityQueue<int, double>([(start, 0)]);
        while (open.TryDequeue(out var vertex, out var cost))
        {
            if (cost > costs[vertex]) continue;
            foreach (var (to, more) in ways[vertex])
                if (cost + more < costs[to]) open.Enqueue(to, costs[to] = cost + more);
        }
        return costs;
    }
}
