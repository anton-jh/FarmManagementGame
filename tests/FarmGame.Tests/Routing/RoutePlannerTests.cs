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

    private static readonly DrivingRules Rules = new(3, 4, 4, 5, HeadlandMetres);
    private static readonly DrivingSpeeds Speeds = new(30, 12);
    private static readonly VehiclePose AtYard = new(10, 10, 0, -1, false);

    /// <summary>A road leads round to an entrance of the far field, by way of a point this far down the map.</summary>
    private static CheckedMap Map(int detourPx, bool hedgeBetween = false)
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
            Boundaries = hedgeBetween ? ValueList.Of(Boundary(1, (90, 210), (310, 210))) : ValueList<Boundary>.Empty,
            Farmyards = ValueList.Of(Farmyard(1, "Yard", 1, 10, 10)),
        };
        var map = Check(definition, Width, height);
        Assert.Empty(map.Problems);
        return map;
    }

    private static RoutePlanner Planner(CheckedMap map, GroundCover nearCover = GroundCover.Stubble)
    {
        var ground = new GroundLayer(map.Fields.WidthPx, map.Fields.HeightPx);
        foreach (var (field, cover) in map.Fields.Fields.Zip([nearCover, GroundCover.Stubble]))
            ground.Set(new FieldLines(field.Pixels, WorkDirection.For(field.Field), 1, map.Fields.WidthPx).Cells, cover);
        return new RoutePlanner(new TravelGraph(map, Rules.HeadlandMetres), Rules, ground);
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

    [Fact]
    public void Goes_further_round_to_avoid_a_standing_crop()
    {
        var map = Map(1200);
        Assert.True(Crosses(ToFarField(Planner(map)), map, Near));
        Assert.False(Crosses(ToFarField(Planner(map, GroundCover.RipeCrop)), map, Near));
    }

    [Fact]
    public void Never_crosses_a_boundary()
    {
        var map = Map(2000, hedgeBetween: true);
        Assert.False(Crosses(ToFarField(Planner(map)), map, Near));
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
