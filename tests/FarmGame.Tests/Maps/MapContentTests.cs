using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Maps;

public sealed class MapContentTests
{
    private const string Source = "test/map.json";

    private static readonly MapDefinition Full = new()
    {
        Name = "Full",
        Image = "map.png",
        MetresPerPixel = 0.5,
        Fields = ValueList.Of(
            Field(1, "North", Part(Rect(0, 0, 10, 10), Rect(2, 2, 4, 4))),
            Field(2, "South", Part(Rect(0, 20, 5, 25)), Part(Rect(6, 20, 9, 25)))),
        RoadNodes = ValueList.Of(Node(1, 0, 15), Node(2, 10, 15), Node(3, 20, 15)),
        RoadSegments = ValueList.Of(Segment(1, 1, 2), Segment(2, 2, 3, 6.5)),
        Entrances = ValueList.Of<Entrance>(PointEntrance(1, 1, 2), SectionEntrance(2, 2, 1, 4.5, 2, 1)),
        Boundaries = ValueList.Of(Boundary(1, (0, 10), (10, 10))),
        Farmyards = ValueList.Of(Farmyard(1, "Home", 1)),
    };

    [Fact]
    public void Content_round_trips_through_json()
    {
        var json = Full.ToJson();

        Assert.Equal(Full, MapDefinition.Parse(json, Source));
        Assert.Contains("\"formatVersion\": 1", json);
        Assert.Contains("\"kind\": \"section\"", json);
    }

    [Fact]
    public void Equal_content_compares_equal_by_value()
    {
        var copy = Full with { Fields = Full.Fields.Select(f => f with { Name = new string(f.Name) }).ToValueList() };

        Assert.Equal(Full, copy);
        Assert.Equal(Full.GetHashCode(), copy.GetHashCode());
        Assert.NotEqual(Full, Full with { Fields = Full.Fields.RemoveAt(0) });
    }

    public static TheoryData<MapDefinition, string> InvalidDefinitions => new()
    {
        { Full with { Fields = Full.Fields.Add(Field(1, "Copy", Rect(0, 0, 1, 1))) }, "There are two of field 1." },
        { Full with { Fields = ValueList.Of(Field(0, "Zero", Rect(0, 0, 1, 1))) }, "Field 0 has an invalid ID; IDs must be positive." },
        { Full with { Fields = ValueList.Of(Field(3, " ", Rect(0, 0, 1, 1))) }, "Field 3 has no name." },
        { Full with { Fields = ValueList.Of(new Field(new FieldId(3), "Empty", ValueList<FieldPart>.Empty)) }, "Field 3 has no parts." },
        { Full with { Fields = ValueList.Of(Field(3, "Line", Ring((0, 0), (5, 5)))) }, "Field 3 has a part with fewer than 3 corners." },
        { Full with { Fields = ValueList.Of(Field(3, "Isle", Part(Rect(0, 0, 9, 9), Ring((1, 1), (2, 2))))) }, "Field 3 has an island with fewer than 3 corners." },
        { Full with { RoadSegments = Full.RoadSegments.Add(Segment(3, 1, 9)) }, "Road segment 3 refers to a road node that doesn't exist." },
        { Full with { RoadSegments = Full.RoadSegments.Add(Segment(3, 1, 1)) }, "Road segment 3 starts and ends at the same node." },
        { Full with { RoadSegments = Full.RoadSegments.Add(Segment(3, 1, 3, 0)) }, "Road segment 3 must have a positive width, got 0." },
        { Full with { Entrances = ValueList.Of<Entrance>(PointEntrance(1, 9, 1)) }, "Entrance 1 refers to a field that doesn't exist." },
        { Full with { Entrances = ValueList.Of<Entrance>(PointEntrance(1, 1, 9)) }, "Entrance 1 refers to a road node that doesn't exist." },
        { Full with { Entrances = ValueList.Of<Entrance>(SectionEntrance(1, 1, 0, 1, 9)) }, "Entrance 1 runs along road segments that don't exist or don't form one connected stretch." },
        { Full with { Entrances = ValueList.Of<Entrance>(SectionEntrance(1, 1, 0, 1, 1, 1)) }, "Entrance 1 runs along road segments that don't exist or don't form one connected stretch." },
        { Full with { Entrances = ValueList.Of<Entrance>(SectionEntrance(1, 1, 3, 2, 1)) }, "Entrance 1 must end after it starts, got 3 to 2 m." },
        { Full with { Boundaries = ValueList.Of(Boundary(1, (0, 0))) }, "Boundary 1 has fewer than 2 points." },
        { Full with { Farmyards = ValueList.Of(Farmyard(1, "Home", 9)) }, "Farmyard 1 refers to a road node that doesn't exist." },
        { Full with { Farmyards = ValueList.Of(Farmyard(1, "", 1)) }, "Farmyard 1 has no name." },
    };

    [Theory]
    [MemberData(nameof(InvalidDefinitions))]
    public void Inconsistent_content_is_refused_at_load(MapDefinition definition, string reason)
    {
        var ex = Assert.Throws<MapLoadException>(() => MapDefinition.Parse(definition.ToJson(), Source));
        Assert.Equal(Source, ex.FilePath);
        Assert.Equal(reason, ex.Reason);
    }

    [Theory]
    [InlineData(""""fields": [ { "id": "one", "name": "A", "parts": [] } ]"""")]
    [InlineData(""""fields": [ { "id": 1.5, "name": "A", "parts": [] } ]"""")]
    [InlineData(""""fields": [ { "id": 1, "name": "A", "parts": [ { "outer": [[0, 0], [5, 0.5], [5, 5]], "islands": [] } ] } ]"""")]
    [InlineData(""""fields": [ { "id": 1, "name": "A", "parts": [ { "outer": [[0, 0, 1], [5, 0], [5, 5]], "islands": [] } ] } ]"""")]
    [InlineData(""""fields": [ null ]"""")]
    [InlineData(""""fields": null"""")]
    [InlineData(""""fields": [ { "id": 1, "name": "A" } ]"""")]
    [InlineData(""""entrances": [ { "kind": "gate", "id": 1, "field": 1, "node": 1 } ]"""")]
    public void Malformed_content_is_refused_as_invalid_json(string content)
    {
        var json = $$"""{ "formatVersion": 1, "name": "Bad", "image": "a.png", {{content}} }""";

        var ex = Assert.Throws<MapLoadException>(() => MapDefinition.Parse(json, Source));

        Assert.StartsWith("The file isn't valid map JSON", ex.Reason);
    }

    [Fact]
    public void A_chain_may_list_its_segments_from_either_end()
    {
        var roads = Full.Roads();

        Assert.Equal([new RoadNodeId(1), new RoadNodeId(2), new RoadNodeId(3)], roads.ResolveChain(ValueList.Of(new RoadSegmentId(1), new RoadSegmentId(2))));
        Assert.Equal([new RoadNodeId(3), new RoadNodeId(2), new RoadNodeId(1)], roads.ResolveChain(ValueList.Of(new RoadSegmentId(2), new RoadSegmentId(1))));
    }

    [Theory]
    [InlineData(10, 25, null)]
    [InlineData(9, 25, "Field 1 has a point at (10, 0), outside the 9×25 image.")]
    [InlineData(10, 24, "Field 2 has a point at (5, 25), outside the 10×24 image.")]
    public void Points_must_lie_on_the_image(int widthPx, int heightPx, string? expected)
    {
        var definition = new MapDefinition
        {
            Name = "Bounds",
            Image = "map.png",
            Fields = ValueList.Of(Field(1, "North", Rect(0, 0, 10, 10)), Field(2, "South", Rect(0, 20, 5, 25))),
            RoadNodes = ValueList.Of(Node(1, 0, 15), Node(2, 9, 15)),
        };

        Assert.Equal(expected, definition.ValidateAgainstImage(widthPx, heightPx));
    }

    [Fact]
    public void The_shipped_map_rules_file_loads()
    {
        var rules = MapRules.LoadFile(Path.Combine(AppContext.BaseDirectory, "data", "map-rules.json"));
        Assert.Equal(10, rules.EntranceMaxGapMetres);
    }

    [Fact]
    public void A_bad_map_rules_file_names_the_file_and_value()
    {
        var path = Path.Combine(Path.GetTempPath(), $"farmgame-rules-{Guid.NewGuid():N}.json");
        File.WriteAllText(path, """{ "entranceMaxGapMetres": -1 }""");
        try
        {
            var ex = Assert.Throws<InvalidDataException>(() => MapRules.LoadFile(path));
            Assert.Equal($"{path}: 'entranceMaxGapMetres' must be zero or more, got -1.", ex.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
