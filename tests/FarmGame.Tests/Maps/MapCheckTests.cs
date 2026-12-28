using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Maps;

/// <summary>
/// One playable layout, then one change at a time. A road runs east along y = 50 from the farmyard.
/// A is north of it with a point entrance; B is south with a section entrance; C touches B's east edge;
/// the road runs through D.
/// </summary>
public sealed class MapCheckTests
{
    private const int Width = 200;
    private const int Height = 100;

    private static readonly MapDefinition Playable = new()
    {
        Name = "Check",
        Image = "map.png",
        MetresPerPixel = 1,
        Fields = ValueList.Of(
            Field(1, "A", Rect(20, 10, 60, 45)),
            Field(2, "B", Rect(70, 55, 110, 90)),
            Field(3, "C", Rect(110, 55, 150, 90)),
            Field(4, "D", Rect(160, 30, 190, 70))),
        RoadNodes = ValueList.Of(Node(1, 10, 50), Node(2, 190, 50), Node(3, 40, 50)),
        RoadSegments = ValueList.Of(Segment(1, 1, 3), Segment(2, 3, 2)),
        Entrances = ValueList.Of<Entrance>(PointEntrance(1, 1, 3), SectionEntrance(2, 2, 30, 70, 2)),
        Farmyards = ValueList.Of(Farmyard(1, "Home", 1, 10, 50)),
    };

    private static List<string> Problems(MapDefinition definition) =>
        Check(definition, Width, Height).Problems.Select(p => p.Message).ToList();

    [Fact]
    public void The_layout_is_playable()
    {
        var map = Check(Playable, Width, Height);

        Assert.Empty(map.Problems);
        Assert.True(map.IsPlayable);
        Assert.Equal(1, map.ToWorld().MetresPerPixel);
    }

    [Fact]
    public void Fields_without_entrances_cannot_be_reached_unless_a_road_runs_inside()
    {
        Assert.Equal(
        [
            "Field 'A' can't be reached from a farmyard.",
            "Field 'B' can't be reached from a farmyard.",
            "Field 'C' can't be reached from a farmyard.",
        ], Problems(Playable with { Entrances = ValueList<Entrance>.Empty }));
    }

    [Fact]
    public void A_boundary_blocks_access_between_touching_fields()
    {
        Assert.Equal(["Field 'C' can't be reached from a farmyard."],
            Problems(Playable with { Boundaries = ValueList.Of(Boundary(1, (110, 55), (110, 90))) }));
    }

    [Fact]
    public void Part_of_a_field_cut_off_by_boundaries_is_reported()
    {
        var problems = Problems(Playable with
        {
            Boundaries = ValueList.Of(Boundary(1, (110, 55), (110, 90)), Boundary(2, (70, 70), (110, 70))),
        });

        Assert.Equal(["Part of field 'B' can't be reached from a farmyard.", "Field 'C' can't be reached from a farmyard."], problems);
    }

    [Fact]
    public void A_boundary_does_not_block_an_entrance()
    {
        Assert.Empty(Problems(Playable with { Boundaries = ValueList.Of(Boundary(1, (70, 55), (110, 55))) }));
    }

    [Fact]
    public void Boundaries_along_a_road_through_a_field_keep_the_rest_of_the_field_out_of_reach()
    {
        var lane = ValueList.Of(Boundary(1, (160, 48), (190, 48)), Boundary(2, (160, 52), (190, 52)));

        Assert.Equal(["Part of field 'D' can't be reached from a farmyard."], Problems(Playable with { Boundaries = lane }));
    }

    [Fact]
    public void Without_a_farmyard_nothing_can_be_reached()
    {
        var problems = Problems(Playable with { Farmyards = ValueList<Farmyard>.Empty });

        Assert.Equal("The map has no farmyard.", problems[0]);
        Assert.Equal(5, problems.Count);
    }

    [Fact]
    public void A_farmyard_must_be_on_a_road()
    {
        var definition = Playable with
        {
            RoadNodes = Playable.RoadNodes.Add(Node(9, 5, 5)),
            Farmyards = Playable.Farmyards.Add(Farmyard(2, "Shed", 9, 5, 5)),
        };

        Assert.Equal(["Farmyard 'Shed' isn't on a road."], Problems(definition));
    }

    [Fact]
    public void A_farmyard_must_lie_around_its_node()
    {
        var home = Playable.Farmyards[0];

        Assert.Equal(["The end of its road isn't inside farmyard 'Home'."], Problems(Playable with { Farmyards = [home with { Outline = Rect(20, 45, 30, 55) }] }));
        Assert.Equal(["The edge of farmyard 'Home' crosses itself."], Problems(Playable with { Farmyards = [home with { Outline = Ring((5, 45), (15, 55), (15, 45), (5, 55)) }] }));
    }

    [Fact]
    public void A_point_entrance_must_be_on_a_road()
    {
        var definition = Playable with
        {
            RoadNodes = Playable.RoadNodes.Add(Node(9, 40, 47)),
            Entrances = Playable.Entrances.SetItem(0, PointEntrance(1, 1, 9)),
        };

        Assert.Contains("An entrance to field 'A' isn't on a road.", Problems(definition));
    }

    [Fact]
    public void An_entrance_reaches_its_field_however_far_the_road_is()
    {
        var definition = Playable with { Fields = Playable.Fields.SetItem(0, Field(1, "A", Rect(20, 5, 60, 10))) };

        Assert.Empty(Problems(definition));
    }

    [Fact]
    public void A_road_along_a_fields_edge_reaches_the_field()
    {
        var definition = Playable with { Fields = Playable.Fields.Add(Field(5, "E", Rect(20, 50, 30, 60))) };

        Assert.Empty(Problems(definition));
    }

    [Fact]
    public void A_road_beside_a_field_without_touching_it_does_not_reach_the_field()
    {
        var definition = Playable with { Fields = Playable.Fields.Add(Field(5, "E", Rect(20, 51, 30, 60))) };

        Assert.Equal(["Field 'E' can't be reached from a farmyard."], Problems(definition));
    }

    [Fact]
    public void A_section_entrance_must_stay_on_its_road()
    {
        var definition = Playable with { Entrances = Playable.Entrances.SetItem(1, SectionEntrance(2, 2, 30, 200, 2)) };

        Assert.Contains("An entrance to field 'B' runs past the end of its road (200 m along a road 150 m long).", Problems(definition));
    }

    [Fact]
    public void Without_a_scale_only_the_scale_is_reported()
    {
        Assert.Equal(["The map's scale isn't set."], Problems(Playable with { MetresPerPixel = null }));
    }

    [Fact]
    public void Overlapping_fields_are_reported()
    {
        var definition = Playable with { Fields = Playable.Fields.Add(Field(5, "E", Rect(50, 40, 65, 48))) };

        Assert.Contains("Fields 'A' and 'E' overlap.", Problems(definition));
    }

    [Fact]
    public void A_self_crossing_field_edge_is_reported()
    {
        var definition = Playable with { Fields = Playable.Fields.Add(Field(5, "E", Ring((70, 0), (90, 20), (90, 0), (70, 20)))) };

        Assert.Contains("The edge of field 'E' crosses itself.", Problems(definition));
    }

    [Fact]
    public void A_field_covering_no_pixels_is_reported()
    {
        var definition = Playable with { Fields = Playable.Fields.Add(Field(5, "E", Ring((100, 0), (101, 0), (101, 1)))) };

        Assert.Equal(["Field 'E' covers no pixels."], Problems(definition));
    }

    [Fact]
    public void A_map_with_problems_has_no_world()
    {
        var map = Check(Playable with { Farmyards = ValueList<Farmyard>.Empty }, Width, Height);

        Assert.False(map.IsPlayable);
        Assert.Throws<InvalidOperationException>(() => map.ToWorld());
    }

    [Fact]
    public void Fields_are_found_by_pixel_and_measured_from_their_pixels()
    {
        var fields = Check(Playable, Width, Height).Fields;

        Assert.Equal("B", fields.FieldAt(75, 60)!.Field.Name);
        Assert.Equal("C", fields.FieldAt(110, 60)!.Field.Name);
        Assert.Null(fields.FieldAt(65, 60));
        Assert.Equal(40 * 35 * 4.0 / 10_000, fields.FieldAt(30, 20)!.AreaHectares(2), 9);
    }
}
