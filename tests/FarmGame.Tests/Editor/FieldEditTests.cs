using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;
using FarmGame.Desktop.Editor.Model;
using static FarmGame.Tests.Editor.EditorTestMaps;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Editor;

public sealed class FieldEditTests
{
    private static readonly MapDefinition TwoFields = MapOf(
        Field(1, "West", Rect(20, 20, 100, 100)),
        Field(2, "East", Rect(100, 20, 180, 100)));

    [Fact]
    public void A_new_field_gives_way_to_the_field_it_overlaps()
    {
        var map = MapOf(Field(1, "West", Rect(20, 20, 100, 100)));

        var result = Applied(FieldEdits.Add(map, Layer(map), Points((60, 40), (160, 40), (160, 80), (60, 80)), []));

        AssertSound(result);
        Assert.Equal(80 * 80, PixelsOf(result, 1).PixelCount);
        Assert.Equal(60 * 40, PixelsOf(result, 2).PixelCount);
        Assert.Equal("Field 2", result.Fields[1].Name);
    }

    [Fact]
    public void A_field_drawn_inside_another_is_refused()
    {
        var map = MapOf(Field(1, "Big", Rect(20, 20, 180, 180)));

        Assert.IsType<Refusal>(FieldEdits.Add(map, Layer(map), Points((50, 50), (90, 50), (90, 90)), []));
    }

    [Fact]
    public void Fields_drawn_anywhere_never_share_a_pixel()
    {
        var random = new Random(7);
        var map = MapOf();
        for (var n = 0; n < 40; n++)
        {
            var count = random.Next(3, 8);
            var ring = Enumerable.Range(0, count).Select(_ => new PixelPoint(random.Next(0, Size + 1), random.Next(0, Size + 1))).ToList();
            if (FieldEdits.Add(map, Layer(map), ring, []) is Applied applied) map = applied.Map;
            AssertSound(map);
        }
        Assert.True(map.Fields.Count > 5);
    }

    [Fact]
    public void A_corner_snapped_onto_a_neighbours_edge_is_shared_by_both()
    {
        var map = MapOf(Field(1, "West", Rect(20, 20, 100, 100)));
        var snap = new Snap(new PixelPoint(100, 60), SnapKind.Edge, new Edge(new PixelPoint(100, 20), new PixelPoint(100, 100)));

        var result = Applied(FieldEdits.Add(map, Layer(map), Points((100, 20), (160, 20), (160, 60), (100, 60)), [snap]));

        Assert.Contains(new PixelPoint(100, 60), result.Fields[0].Parts[0].Outer);
        Assert.Equal(80 * 80, PixelsOf(result, 1).PixelCount);
        Assert.Equal(60 * 40, PixelsOf(result, 2).PixelCount);
    }

    [Fact]
    public void Shared_corners_move_together_and_leave_no_gap()
    {
        var map = TwoFields;
        var corners = PointEdits.PointsAt(map, new PixelPoint(100, 20));
        Assert.Equal(2, corners.Count);

        var result = Applied(PointEdits.MoveAndFit(map, Layer(map), corners.ToList(), 20, 0, null, new PixelPoint(120, 20)));

        AssertSound(result);
        Assert.Equal(PixelsOf(TwoFields, 1).Union(PixelsOf(TwoFields, 2)).PixelCount, PixelsOf(result, 1).PixelCount + PixelsOf(result, 2).PixelCount);
        Assert.True(PixelsOf(result, 1).PixelCount > PixelsOf(TwoFields, 1).PixelCount);
    }

    [Fact]
    public void Moving_one_of_two_shared_corners_makes_the_moved_field_give_way()
    {
        var map = TwoFields;
        var corner = PointEdits.PointsAt(map, new PixelPoint(100, 20)).OfType<CornerItem>().Single(c => c.Field == new FieldId(1));

        var result = Applied(PointEdits.MoveAndFit(map, Layer(map), [corner], 20, 0, null, new PixelPoint(120, 20)));

        AssertSound(result);
        Assert.Equal(PixelsOf(TwoFields, 2), PixelsOf(result, 2));
    }

    [Theory]
    [InlineData(20, 20, 10, 10)]
    [InlineData(20, 100, 5, 110)]
    [InlineData(100, 20, 110, 5)]
    public void A_moved_corner_stays_selected_after_fitting(int fromX, int fromY, int toX, int toY)
    {
        var map = TwoFields;
        var corners = PointEdits.PointsAt(map, new PixelPoint(fromX, fromY));

        var result = Assert.IsType<Applied>(PointEdits.MoveAndFit(map, Layer(map), corners, toX - fromX, toY - fromY, null, new PixelPoint(toX, toY)));

        Assert.NotEmpty(result.Select);
        Assert.All(result.Select, item => Assert.Equal(new PixelPoint(toX, toY), PointEdits.PositionOf(result.Map, item)));
    }

    [Fact]
    public void A_selected_corner_is_carried_by_where_it_is_not_by_its_number()
    {
        var before = TwoFields;
        var corner = PointEdits.PointsAt(before, new PixelPoint(20, 20)).Single();
        var moved = Applied(PointEdits.MoveAndFit(before, Layer(before), [PointEdits.PointsAt(before, new PixelPoint(100, 20))[0]], 10, -10, null, new PixelPoint(110, 10)));

        var carried = PointEdits.Carry(before, moved, [corner, new FieldItem(new FieldId(2))]);

        Assert.Equal(2, carried.Count);
        Assert.Equal(new PixelPoint(20, 20), PointEdits.PositionOf(moved, carried[0]));
        Assert.Equal(new FieldItem(new FieldId(2)), carried[1]);
        Assert.Empty(PointEdits.Carry(moved, before, PointEdits.PointsAt(moved, new PixelPoint(110, 10))));
    }

    [Fact]
    public void Splitting_then_joining_covers_the_same_pixels()
    {
        var map = TwoFields;
        var before = PixelsOf(map, 1);

        var split = Applied(FieldEdits.Split(map, Layer(map), new FieldId(1), Points((40, 10), (40, 110))));
        AssertSound(split);
        Assert.Equal(3, split.Fields.Count);
        Assert.Equal(before, PixelsOf(split, 1).Union(PixelsOf(split, 3)));
        Assert.Equal(60 * 80, PixelsOf(split, 1).PixelCount);
        Assert.Equal(20 * 80, PixelsOf(split, 3).PixelCount);

        var joined = Applied(FieldEdits.Join(split, Layer(split), [new FieldId(1), new FieldId(3)]));
        AssertSound(joined);
        Assert.Equal(before, PixelsOf(joined, 1));
        Assert.Equal("West", joined.Fields.Single(f => f.Id == new FieldId(1)).Name);
    }

    [Fact]
    public void A_bent_cut_line_splits_and_keeps_every_pixel()
    {
        var map = TwoFields;
        var before = PixelsOf(map, 1);

        var split = Applied(FieldEdits.Split(map, Layer(map), new FieldId(1), Points((10, 60), (60, 60), (60, 110))));

        AssertSound(split);
        Assert.Equal(before, PixelsOf(split, 1).Union(PixelsOf(split, 3)));
        Assert.Equal(40 * 40, PixelsOf(split, 3).PixelCount);
    }

    [Fact]
    public void A_cut_line_that_misses_the_field_is_refused()
    {
        Assert.IsType<Refusal>(FieldEdits.Split(TwoFields, Layer(TwoFields), new FieldId(1), Points((10, 150), (190, 150))));
    }

    [Fact]
    public void Splitting_moves_each_entrance_to_the_nearer_piece()
    {
        var map = TwoFields with
        {
            RoadNodes = [Node(1, 25, 10), Node(2, 95, 10)],
            Entrances = [PointEntrance(1, 1, 1), PointEntrance(2, 1, 2)],
        };

        var split = Applied(FieldEdits.Split(map, Layer(map), new FieldId(1), Points((40, 10), (40, 110))));

        Assert.Equal(new FieldId(3), split.Entrances[0].Field);
        Assert.Equal(new FieldId(1), split.Entrances[1].Field);
    }

    [Fact]
    public void An_island_cuts_its_pixels_out_of_the_field()
    {
        var result = Applied(FieldEdits.AddIsland(TwoFields, Layer(TwoFields), new FieldId(1), Points((40, 40), (60, 40), (60, 60), (40, 60))));

        AssertSound(result);
        Assert.Equal(80 * 80 - 20 * 20, PixelsOf(result, 1).PixelCount);
        Assert.Single(result.Fields[0].Parts[0].Islands);
    }

    [Fact]
    public void An_island_over_the_edge_cuts_the_edge_back()
    {
        var result = Applied(FieldEdits.AddIsland(TwoFields, Layer(TwoFields), new FieldId(1), Points((10, 10), (40, 10), (40, 110), (10, 110))));

        Assert.Empty(result.Fields[0].Parts[0].Islands);
        Assert.Equal(60 * 80, PixelsOf(result, 1).PixelCount);
    }

    [Fact]
    public void Joining_fields_that_dont_touch_gives_one_field_in_two_parts()
    {
        var map = MapOf(Field(1, "A", Rect(10, 10, 50, 50)), Field(2, "B", Rect(100, 100, 150, 150)));

        var result = Applied(FieldEdits.Join(map, Layer(map), [new FieldId(2), new FieldId(1)]));

        var field = Assert.Single(result.Fields);
        Assert.Equal("B", field.Name);
        Assert.Equal(2, field.Parts.Count);
    }

    [Fact]
    public void Deleting_a_shared_corner_keeps_the_edge_shared()
    {
        var map = Applied(FieldEdits.Add(MapOf(Field(1, "West", Rect(20, 20, 100, 100))), Layer(MapOf(Field(1, "West", Rect(20, 20, 100, 100)))),
            Points((100, 20), (160, 20), (160, 60), (100, 60)),
            [new Snap(new PixelPoint(100, 60), SnapKind.Edge, new Edge(new PixelPoint(100, 20), new PixelPoint(100, 100)))]));
        var corner = PointEdits.PointsAt(map, new PixelPoint(100, 60))[0];

        var result = Applied(MapEdits.Delete(map, Layer(map), [corner]));

        AssertSound(result);
        Assert.DoesNotContain(new PixelPoint(100, 60), result.Fields[0].Parts[0].Outer);
        Assert.Equal(80 * 80, PixelsOf(result, 1).PixelCount);
    }

    [Fact]
    public void Deleting_a_field_deletes_its_entrances()
    {
        var map = TwoFields with { RoadNodes = [Node(1, 25, 10)], Entrances = [PointEntrance(1, 1, 1)] };

        var result = Applied(MapEdits.Delete(map, Layer(map), [new FieldItem(new FieldId(1))]));

        Assert.Single(result.Fields);
        Assert.Empty(result.Entrances);
        Assert.Empty(result.RoadNodes);
    }
}
