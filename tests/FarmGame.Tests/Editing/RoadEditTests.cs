using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Editing;
using static FarmGame.Tests.Editing.EditorTestMaps;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Editing;

/// <summary>A road west to east along y = 100: nodes 1 (x 0), 2 (x 100), 3 (x 200); segments 1 (1→2) and 2 (2→3).</summary>
public sealed class RoadEditTests
{
    private static readonly MapDefinition Road = MapOf(Field(1, "North", Rect(20, 40, 180, 95))) with
    {
        RoadNodes = [Node(1, 0, 100), Node(2, 100, 100), Node(3, 200, 100)],
        RoadSegments = [Segment(1, 1, 2), Segment(2, 2, 3)],
        Farmyards = [Farmyard(1, "Home", 1, 0, 100)],
        Entrances = [SectionEntrance(1, 1, 50, 150, 1, 2), SectionEntrance(2, 1, 10, 60, 2)],
    };

    [Fact]
    public void Splitting_a_segment_keeps_entrances_on_the_same_stretch()
    {
        var (map, node) = RoadEdits.SplitSegment(Road, new RoadSegmentId(1), new PixelPoint(50, 100));

        Assert.Null(map.Validate());
        Assert.Equal(new PixelPoint(50, 100), map.Roads().Node(node).Position);
        var through = Assert.IsType<SectionEntrance>(map.Entrances[0]);
        Assert.Equal([new RoadSegmentId(1), new RoadSegmentId(3), new RoadSegmentId(2)], through.Segments);
        Assert.NotNull(map.Roads().ResolveChain(through.Segments));
        Assert.Empty(TestMaps.Check(map, Size, Size).Problems);
    }

    [Fact]
    public void Splitting_a_segment_the_chain_runs_backwards_along_keeps_the_order()
    {
        var reversed = Road with { Entrances = [SectionEntrance(1, 1, 50, 150, 2, 1)] };

        var (map, _) = RoadEdits.SplitSegment(reversed, new RoadSegmentId(1), new PixelPoint(50, 100));

        var entrance = Assert.IsType<SectionEntrance>(map.Entrances[0]);
        Assert.Equal([new RoadSegmentId(2), new RoadSegmentId(3), new RoadSegmentId(1)], entrance.Segments);
        Assert.Equal(new RoadNodeId(3), map.Roads().ResolveChain(entrance.Segments)![0]);
    }

    [Fact]
    public void Placing_on_a_segment_end_reuses_its_node()
    {
        var (map, node) = RoadEdits.Place(Road, new OnSegment(new RoadSegmentId(1), new PixelPoint(100, 100)));

        Assert.Same(Road, map);
        Assert.Equal(new RoadNodeId(2), node);
    }

    [Fact]
    public void Deleting_a_node_takes_its_segments_and_what_used_them()
    {
        var map = RoadEdits.Delete(Road, [new RoadNodeId(2)], []);

        Assert.Null(map.Validate());
        Assert.Empty(map.RoadSegments);
        Assert.Empty(map.Entrances);
        Assert.Equal([new RoadNodeId(1)], map.RoadNodes.Select(n => n.Id));
        Assert.Single(map.Farmyards);
    }

    [Fact]
    public void Merging_nodes_drops_segments_that_would_loop()
    {
        var map = RoadEdits.MergeNodes(Road, new RoadNodeId(2), new RoadNodeId(1), Size, Size);

        Assert.Null(map.Validate());
        Assert.Equal([new RoadSegmentId(2)], map.RoadSegments.Select(s => s.Id));
        Assert.Equal(new RoadNodeId(1), map.RoadSegments[0].From);
        Assert.Equal([new EntranceId(2)], map.Entrances.Select(e => e.Id));
    }

    [Fact]
    public void Connecting_joined_nodes_again_adds_nothing()
    {
        Assert.Same(Road, RoadEdits.Connect(Road, new RoadNodeId(2), new RoadNodeId(1)));
    }

    [Fact]
    public void A_stretch_across_two_segments_measures_from_the_chain_start()
    {
        var stretch = EntranceEdits.FindStretch(Road.Roads(), new RoadSegmentId(1), new PixelPoint(30, 100), new RoadSegmentId(2), new PixelPoint(170, 100))!;

        Assert.Equal([new RoadSegmentId(1), new RoadSegmentId(2)], stretch.Segments);
        Assert.Equal(30, stretch.StartPx, 9);
        Assert.Equal(170, stretch.EndPx, 9);
    }

    [Fact]
    public void A_stretch_dragged_backwards_runs_the_chain_the_other_way()
    {
        var stretch = EntranceEdits.FindStretch(Road.Roads(), new RoadSegmentId(2), new PixelPoint(170, 100), new RoadSegmentId(1), new PixelPoint(30, 100))!;

        Assert.Equal([new RoadSegmentId(2), new RoadSegmentId(1)], stretch.Segments);
        Assert.Equal(30, stretch.StartPx, 9);
        Assert.Equal(170, stretch.EndPx, 9);
    }

    [Fact]
    public void Deleting_a_farmyard_on_a_lone_node_removes_the_node()
    {
        var map = Road with { RoadNodes = Road.RoadNodes.Add(Node(9, 150, 150)), Farmyards = Road.Farmyards.Add(Farmyard(2, "Barn", 9, 150, 150)) };

        var result = FarmyardEdits.Delete(map, [new FarmyardId(2)]);

        Assert.DoesNotContain(result.RoadNodes, n => n.Id == new RoadNodeId(9));
    }

    [Fact]
    public void A_farmyard_moves_with_its_node_and_stays_on_the_map()
    {
        var home = Road with { Farmyards = [Farmyard(1, "Home", 2, 100, 100)] };

        Assert.Equal(Rect(105, 85, 115, 95), RoadEdits.MoveNode(home, new RoadNodeId(2), new PixelPoint(110, 90), Size, Size).Farmyards[0].Outline);
        Assert.Equal(Rect(0, 95, 5, 105), RoadEdits.MergeNodes(home, new RoadNodeId(2), new RoadNodeId(1), Size, Size).Farmyards[0].Outline);
    }

    [Fact]
    public void A_new_farmyard_lies_around_its_node()
    {
        var added = Assert.IsType<Applied>(FarmyardEdits.Add(Road, new RoadNodeId(3), Size, Size)).Map;

        Assert.Null(added.Validate() ?? added.ValidateAgainstImage(Size, Size));
        Assert.Empty(TestMaps.Check(added, Size, Size).Problems);
    }

    [Fact]
    public void Undo_and_redo_step_through_the_maps_and_track_saving()
    {
        var history = new EditHistory(Road);
        var renamed = Applied(MapEdits.Rename(Road, "Renamed"));
        var scaled = Applied(MapEdits.SetScale(renamed, 100, 50));

        history.Apply(renamed);
        history.Apply(scaled);
        history.MarkSaved();
        Assert.Equal(0, history.UnsavedSteps);
        history.Undo();
        history.Undo();

        Assert.Same(Road, history.Current);
        Assert.True(history.IsDirty);
        Assert.Equal(2, history.UnsavedSteps);
        Assert.False(history.CanUndo);

        history.Redo();
        history.Redo();
        Assert.Same(scaled, history.Current);
        Assert.Equal(0.5, history.Current.MetresPerPixel);
        Assert.False(history.IsDirty);

        history.Undo();
        Assert.Equal(1, history.UnsavedSteps);
        history.Apply(Applied(MapEdits.Rename(renamed, "Other")));
        Assert.False(history.CanRedo);
        Assert.Null(history.UnsavedSteps);
    }

    [Fact]
    public void A_road_crossing_one_segment_twice_joins_both_pieces_and_adds_nothing_along_it()
    {
        var result = RoadEdits.AddRoad(Road,
        [
            new FreePoint(new PixelPoint(50, 150)),
            new OnSegment(new RoadSegmentId(1), new PixelPoint(50, 100)),
            new OnSegment(new RoadSegmentId(1), new PixelPoint(70, 100)),
            new FreePoint(new PixelPoint(70, 150)),
        ]);

        var applied = Assert.IsType<Applied>(result);
        var map = applied.Map;
        Assert.Null(map.Validate());
        Assert.Equal(2, applied.Select.Count);
        var roads = map.Roads();
        var onMainRoad = map.RoadNodes.Where(n => n.Position.Y == 100).Select(n => n.Position.X).Order().ToList();
        Assert.Equal([0, 50, 70, 100, 200], onMainRoad);
        Assert.All(map.RoadNodes.Where(n => n.Position is { Y: 100, X: 50 or 70 }), n => Assert.Equal(3, roads.SegmentsAtNode(n.Id).Count));
        Assert.Empty(TestMaps.Check(map, Size, Size).Problems);
    }

    [Fact]
    public void A_road_needs_two_points()
    {
        Assert.IsType<Refusal>(RoadEdits.AddRoad(Road, [new FreePoint(new PixelPoint(5, 5)), new FreePoint(new PixelPoint(5, 5))]));
    }

    [Fact]
    public void A_road_back_to_its_first_point_closes_on_the_same_node()
    {
        PixelPoint a = new(10, 10), b = new(40, 10), c = new(40, 30);

        var map = Applied(RoadEdits.AddRoad(Road, [new FreePoint(a), new FreePoint(b), new FreePoint(c), new FreePoint(a)]));

        Assert.Null(map.Validate());
        Assert.Single(map.RoadNodes, n => n.Position == a);
        Assert.Equal(Road.RoadSegments.Count + 3, map.RoadSegments.Count);
    }

    [Fact]
    public void Applying_an_equal_map_adds_no_step()
    {
        var history = new EditHistory(Road);

        history.Apply(Road with { });

        Assert.False(history.CanUndo);
        Assert.False(history.IsDirty);
    }

    [Fact]
    public void Snapping_prefers_points_then_edges_and_rounds_to_pixel_corners()
    {
        var roads = Road.Roads();

        var onNode = Snapping.Find(Road, roads, 103.2, 101, 5, SnapTargets.All, Size, Size);
        Assert.Equal((SnapKind.Point, new RoadNodeId(2)), (onNode.Kind, onNode.Node));

        var onRoad = Snapping.Find(Road, roads, 60.4, 102, 5, SnapTargets.Roads, Size, Size);
        Assert.Equal(new Snap(new PixelPoint(60, 100), SnapKind.Edge, new Edge(new PixelPoint(0, 100), new PixelPoint(100, 100)), Segment: new RoadSegmentId(1)), onRoad);

        var free = Snapping.Find(Road, roads, 60.6, 20.4, 5, SnapTargets.All, Size, Size);
        Assert.Equal(new Snap(new PixelPoint(61, 20), SnapKind.None), free);
    }
}
