using FarmGame.Core.Collections;
using FarmGame.Core.Routing;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Routing;

public sealed class RoutePlannerTests
{
    private const int Width = 420;
    private const int HeadlandMetres = 12;

    /// <summary>The near field touches the road by the farmyard. The far field lies behind it.</summary>
    private static readonly FieldId Near = new(1), Far = new(2);

    private static readonly DrivingRules Rules = new(3, 4, new GroundWeights(1, 4, 1, 8, 8), 2.5, HeadlandMetres);
    private static readonly DrivingSpeeds Speeds = new(30, 12);
    private static readonly VehiclePose AtYard = new(10, 10, 0, -1, false);

    /// <summary>A road leads round to an entrance of the far field, by way of a point this far down the map.</summary>
    private static CheckedMap Map(int detourPx, bool hedgeBetween = false, bool hedgeAcrossFar = false)
    {
        var height = Math.Max(450, detourPx + 10);
        var definition = new MapDefinition
        {
            Name = "Test",
            Image = "map.png",
            MetresPerPixel = 1,
            Fields = ValueList.Of(
                Field(1, "Near", Part(Rect(100, 10, 300, 210), Rect(105, 90, 200, 120))),
                Field(2, "Far", Rect(100, 210, 300, 410))),
            RoadNodes = ValueList.Of(Node(1, 10, 10), Node(2, 400, 10), Node(3, 20, detourPx), Node(4, 60, 300)),
            RoadSegments = ValueList.Of(Segment(1, 1, 2), Segment(2, 1, 3), Segment(3, 3, 4)),
            Entrances = ValueList.Of<Entrance>(PointEntrance(1, 2, 4)),
            Boundaries = hedgeBetween ? ValueList.Of(Boundary(1, (90, 210), (310, 210)))
                : hedgeAcrossFar ? ValueList.Of(Boundary(1, (200, 210), (200, 415)))
                : ValueList<Boundary>.Empty,
            Farmyards = ValueList.Of(Farmyard(1, "Yard", 1, 10, 10)),
        };
        var map = Check(definition, Width, height);
        Assert.Empty(map.Problems);
        return map;
    }

    private static RoutePlanner Planner(CheckedMap map, GroundCover nearCover = GroundCover.Stubble) => Planner(map, Ground(map, nearCover));

    private static RoutePlanner Planner(CheckedMap map, GroundLayer ground) => new(new TravelGraph(map, Rules.HeadlandMetres), Rules, ground);

    private static GroundLayer Ground(CheckedMap map, GroundCover nearCover = GroundCover.Stubble)
    {
        var ground = new GroundLayer(map.Fields.WidthPx, map.Fields.HeightPx);
        foreach (var (field, cover) in map.Fields.Fields.Zip([nearCover, GroundCover.Stubble]))
            ground.Set(new FieldLines(field.Pixels, WorkDirection.For(field.Field), 1, map.Fields.WidthPx).Cells, cover);
        return ground;
    }

    private static Route ToFarField(RoutePlanner planner) => planner.ToField(AtYard, planner.Graph.Yard, Speeds, Far, 150.5, 300.5);

    /// <summary>The pixels a route drives over on fields, sampled closely.</summary>
    private static List<(int X, int Y)> GroundDriven(Route route)
    {
        var pixels = new List<(int, int)>();
        foreach (var leg in route.Legs.Where(l => l.Surface == RouteSurface.Field))
        {
            var samples = 4 * (int)(Math.Abs(leg.ToX - leg.FromX) + Math.Abs(leg.ToY - leg.FromY)) + 1;
            for (var i = 0; i <= samples; i++)
                pixels.Add(((int)Math.Floor(leg.FromX + (leg.ToX - leg.FromX) * i / samples), (int)Math.Floor(leg.FromY + (leg.ToY - leg.FromY) * i / samples)));
        }
        return pixels;
    }

    private static bool Crosses(Route route, CheckedMap map, FieldId field) =>
        GroundDriven(route).Any(p => map.Fields.FieldAt(p.X, p.Y)?.Field.Id == field);

    [Fact]
    public void Takes_the_road_even_when_crossing_a_field_is_shorter()
    {
        var map = Map(400);
        var route = ToFarField(Planner(map));
        Assert.False(Crosses(route, map, Near));
        Assert.Contains(route.Legs, l => l.Surface == RouteSurface.Road);
    }

    [Fact]
    public void Crosses_a_field_on_its_headland_when_the_road_is_much_longer()
    {
        var map = Map(2000);
        var route = ToFarField(Planner(map));
        var driven = GroundDriven(route).Where(p => p.Y < 210).ToArray();
        Assert.NotEmpty(driven);
        // The headland, and at most the small square of ground it ends in.
        Assert.All(driven, p => Assert.InRange(Math.Min(Math.Min(p.X - 100, 299 - p.X), Math.Min(p.Y - 10, 209 - p.Y)), 0, HeadlandMetres + 8));
    }

    [Theory]
    [InlineData(GroundCover.Stubble, true)]
    [InlineData(GroundCover.Drilled, true)]
    [InlineData(GroundCover.Cultivated, false)]
    [InlineData(GroundCover.YoungCrop, false)]
    [InlineData(GroundCover.RipeCrop, false)]
    public void Goes_further_round_to_spare_the_ground_that_counts_more(GroundCover cover, bool crosses)
    {
        var map = Map(1200);
        Assert.Equal(crosses, Crosses(ToFarField(Planner(map, cover)), map, Near));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stays_on_the_stubble_when_the_headland_beside_it_is_cultivated(bool hedgeBetween)
    {
        // The far field is cultivated down to the stubble, and ripe below it.
        var map = Map(400, hedgeBetween);
        var ground = Ground(map);
        for (var y = 210; y < 410; y++)
        for (var x = 100; x < 300; x++)
            if (y is < 224 or >= 264) ground.Set([y * Width + x], y < 224 ? GroundCover.Cultivated : GroundCover.RipeCrop);
        var route = Planner(map, ground).ToField(new VehiclePose(130.5, 240.5, 1, 0, false), new GroundPlace(130, 240), Speeds, Far, 270.5, 240.5);
        var driven = GroundDriven(route);
        Assert.NotEmpty(driven);
        Assert.All(driven, p => Assert.Equal(GroundCover.Stubble, ground[p.X, p.Y]));
    }

    /// <summary>Across the near field, which has the road along its top edge.</summary>
    private static Route Across(double y) =>
        Planner(Map(400)).ToField(new VehiclePose(130.5, y, 1, 0, false), new GroundPlace(130, (int)y), Speeds, Near, 270.5, y);

    [Theory]
    [InlineData(20.5, true)]
    [InlineData(80.5, false)]
    public void Leaves_the_field_it_is_on_only_when_the_road_is_faster(double y, bool usesRoad)
    {
        var route = Across(y);
        Assert.Equal(usesRoad, route.Legs.Any(l => l.Surface == RouteSurface.Road));
        Assert.Equal(usesRoad, route.DurationMs < 140 * 3600 / Speeds.FieldKmPerHour);
    }

    [Theory]
    [InlineData(GroundCover.Stubble, true)]
    [InlineData(GroundCover.RipeCrop, false)]
    public void Takes_no_faster_road_through_a_crop(GroundCover byTheRoad, bool usesRoad)
    {
        var map = Map(400);
        var ground = Ground(map);
        for (var y = 10; y < 50; y++)
        for (var x = 100; x < 300; x++) ground.Set([y * Width + x], byTheRoad);
        // Hardly minds the crop, so the way through it is the cheapest.
        var careless = Speeds with { StandingCropWeight = 0.25 };
        var route = Planner(map, ground).ToField(new VehiclePose(112.5, 54.5, 1, 0, false), new GroundPlace(112, 54), careless, Near, 288.5, 54.5);
        Assert.Equal(usesRoad, route.Legs.Any(l => l.Surface == RouteSurface.Road));
    }

    [Theory]
    [InlineData(160, false)]
    [InlineData(9, true)]
    public void Leaves_the_field_it_is_on_rather_than_ruin_much_crop(int cropPx, bool crosses)
    {
        // A ripe band across all of the far field.
        var map = Map(400);
        var ground = Ground(map);
        for (var y = 210; y < 410; y++)
        for (var x = 200 - cropPx / 2; x < 200 + (cropPx + 1) / 2; x++) ground.Set([y * Width + x], GroundCover.RipeCrop);
        var route = Planner(map, ground).ToField(new VehiclePose(110.5, 300.5, 1, 0, false), new GroundPlace(110, 300), Speeds, Far, 290.5, 300.5);
        Assert.Equal(crosses, GroundDriven(route).Any(p => ground[p.X, p.Y] == GroundCover.RipeCrop));
    }

    [Fact]
    public void Never_crosses_a_boundary()
    {
        var map = Map(2000, hedgeBetween: true);
        Assert.False(Crosses(ToFarField(Planner(map)), map, Near));
    }

    [Fact]
    public void Leaves_the_field_it_is_on_when_a_boundary_splits_it()
    {
        var map = Map(400, hedgeAcrossFar: true);
        var route = Planner(map).ToField(new VehiclePose(150.5, 300.5, 1, 0, false), new GroundPlace(150, 300), Speeds, Far, 250.5, 300.5);
        Assert.True(Crosses(route, map, Near));
    }

    [Theory]
    [InlineData(400)]
    [InlineData(2000)]
    public void Every_leg_starts_where_the_last_one_ended_and_field_legs_stay_on_the_fields(int detourPx)
    {
        var map = Map(detourPx);
        var planner = Planner(map);
        var route = ToFarField(planner);
        var (x, y) = (AtYard.XPx, AtYard.YPx);
        foreach (var leg in route.Legs)
        {
            Assert.Equal((x, y), (leg.FromX, leg.FromY));
            (x, y) = (leg.ToX, leg.ToY);
        }
        Assert.Equal((150.5, 300.5), (x, y));
        Assert.All(GroundDriven(route), p => Assert.True(planner.Graph.CellAt(p.X, p.Y) >= 0));
    }

    [Fact]
    public void Drives_round_an_island()
    {
        // From above the island to below it.
        var planner = Planner(Map(400));
        var route = planner.ToField(new VehiclePose(150.5, 60.5, 0, 1, false), new GroundPlace(150, 60), Speeds, Near, 150.5, 150.5);
        var driven = GroundDriven(route);
        Assert.NotEmpty(driven);
        Assert.All(driven, p => Assert.False(p is { X: >= 105 and < 200, Y: >= 90 and < 120 }));
    }

    [Fact]
    public void Takes_as_long_as_its_speeds_say()
    {
        var route = ToFarField(Planner(Map(400)));
        double Metres(bool onRoad) => route.Legs.Where(l => l.Surface == RouteSurface.Road == onRoad)
            .Sum(l => Math.Sqrt(Math.Pow(l.ToX - l.FromX, 2) + Math.Pow(l.ToY - l.FromY, 2)));
        Assert.Equal(Metres(true) * 3600 / 30 + Metres(false) * 3600 / 12, route.DurationMs, 1.0);
        Assert.Equal((AtYard.XPx, AtYard.YPx), (route.PoseAt(0).XPx, route.PoseAt(0).YPx));
        Assert.Equal((150.5, 300.5), (route.PoseAt(route.DurationMs).XPx, route.PoseAt(route.DurationMs).YPx));
    }

    [Theory]
    [InlineData(400)]
    [InlineData(2000)]
    public void A_new_route_can_start_anywhere_along_another_and_takes_no_longer_than_the_rest_of_it(int detourPx)
    {
        var planner = Planner(Map(detourPx));
        var route = ToFarField(planner);
        for (var part = 0; part <= 40; part++)
        {
            var ms = route.DurationMs * part / 40;
            var pose = route.PoseAt(ms);
            var place = route.PlaceAt(ms, planner.Graph);
            var again = planner.ToField(pose, place, Speeds, Far, 150.5, 300.5);
            Assert.Equal((pose.XPx, pose.YPx), (again.PoseAt(0).XPx, again.PoseAt(0).YPx));
            // A little slack: routes are compared by the middles of ground cells.
            Assert.InRange(again.DurationMs, 0, route.DurationMs - ms + 15_000);
        }
    }

    [Fact]
    public void An_entrance_is_where_the_way_in_leaves_the_road()
    {
        var planner = Planner(Map(400));
        var entrance = planner.ToEntrance(AtYard, planner.Graph.Yard, Speeds, Far);
        var end = entrance.PoseAt(entrance.DurationMs);
        Assert.IsType<RoadPlace>(entrance.End);
        Assert.Equal((60, 300), (end.XPx, end.YPx));

        // Already there: nothing to drive.
        Assert.Equal(0, planner.ToEntrance(end, entrance.End, Speeds, Far).DurationMs);
    }

    [Fact]
    public void A_way_in_that_doesnt_use_a_road_ends_on_the_field()
    {
        // From the near field, going round by road to the one behind it is much longer.
        var planner = Planner(Map(2000, hedgeBetween: false));
        var route = planner.ToEntrance(new VehiclePose(200.5, 195.5, 0, 1, false), new GroundPlace(200, 195), Speeds, Far);
        var end = Assert.IsType<GroundPlace>(route.End);
        Assert.Equal(planner.Graph.FieldIndex(Far), planner.Graph.Cells[planner.Graph.CellAt(end.X, end.Y)].Field);
        Assert.DoesNotContain(route.Legs, l => l.Surface == RouteSurface.Road);
    }

    [Fact]
    public void Leaves_a_field_by_the_nearest_way_to_the_road()
    {
        var planner = Planner(Map(400));
        var route = planner.ToRoad(new VehiclePose(110.5, 300.5, 0, 1, false), new GroundPlace(110, 300), Speeds);
        var end = route.PoseAt(route.DurationMs);
        Assert.IsType<RoadPlace>(route.End);
        Assert.Equal((60, 300), (end.XPx, end.YPx));
        Assert.Equal(0, planner.ToRoad(end, route.End, Speeds).DurationMs);
    }

    [Fact]
    public void The_same_question_has_the_same_answer_whatever_was_asked_before()
    {
        var map = Map(2000);
        var fresh = ToFarField(Planner(map));
        var used = Planner(map);
        used.ToRoad(new VehiclePose(110.5, 300.5, 0, 1, false), new GroundPlace(110, 300), Speeds);
        used.ToEntrance(AtYard, used.Graph.Yard, Speeds, Near);
        Assert.Equal(fresh.Legs, ToFarField(used).Legs);
    }
}
