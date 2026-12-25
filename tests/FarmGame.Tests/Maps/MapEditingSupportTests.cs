using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Maps;

/// <summary>The Core pieces the editor builds on: incremental field pixels, saving and making maps, unreachable pixels.</summary>
public sealed class MapEditingSupportTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("farmgame-editing-");

    public void Dispose() => _root.Delete(recursive: true);

    [Fact]
    public void A_field_layer_reworks_only_fields_that_changed()
    {
        var a = Field(1, "A", Rect(0, 0, 10, 10));
        var b = Field(2, "B", Rect(20, 0, 30, 10));
        var layer = new FieldLayer([a, b], 50, 50);

        var moved = b with { Parts = [Part(Rect(20, 0, 40, 10))] };
        var next = layer.WithFields([a, moved]);

        Assert.Same(layer.Fields[0], next.Fields[0]);
        Assert.Equal(200, next.Fields[1].Pixels.PixelCount);
        Assert.Equal((50, 50), (next.WidthPx, next.HeightPx));
    }

    [Fact]
    public void Saving_replaces_the_file_and_leaves_no_temporary_file()
    {
        var path = Path.Combine(_root.FullName, "map.json");
        File.WriteAllText(path, "old");
        var definition = new MapDefinition { Name = "Saved", Image = "map.png" };

        definition.SaveFile(path);

        Assert.Equal(definition, MapDefinition.LoadFile(path));
        Assert.Equal(["map.json"], Directory.GetFiles(_root.FullName).Select(Path.GetFileName));
    }

    [Fact]
    public void Saving_an_invalid_definition_is_refused_and_keeps_the_file()
    {
        var path = Path.Combine(_root.FullName, "map.json");
        File.WriteAllText(path, "old");

        Assert.Throws<InvalidOperationException>(() => new MapDefinition { Name = "", Image = "map.png" }.SaveFile(path));
        Assert.Equal("old", File.ReadAllText(path));
    }

    [Fact]
    public void Creating_a_map_copies_the_image_into_a_folder_named_after_it()
    {
        var image = Path.Combine(_root.FullName, "Aerial Photo.BMP");
        TestImages.WriteBmp(image, 4, 3, (_, _) => (10, 20, 30));
        var library = new MapLibrary(Path.Combine(_root.FullName, "maps"), Rules);

        var first = library.Create(new MapDefinition { Name = "Hill Farm: North", Image = "unused" }, image);
        var second = library.Create(new MapDefinition { Name = "Hill Farm: North", Image = "unused" }, image);

        Assert.Equal(new MapId("Hill Farm North"), first);
        Assert.Equal(new MapId("Hill Farm North 2"), second);
        var listing = Assert.Single(library.List(), m => m.Id == first);
        Assert.Equal("map.bmp", listing.Map!.Definition.Image);
        Assert.Equal((4, 3), (listing.Map.Header.WidthPx, listing.Map.Header.HeightPx));
    }

    [Fact]
    public void A_map_that_cant_be_made_leaves_no_folder_behind()
    {
        var library = new MapLibrary(Path.Combine(_root.FullName, "maps"), Rules);

        Assert.ThrowsAny<IOException>(() => library.Create(new MapDefinition { Name = "Lost", Image = "x" }, Path.Combine(_root.FullName, "missing.png")));
        Assert.False(Directory.Exists(library.FolderPath(new MapId("Lost"))));
    }

    [Fact]
    public void The_check_reports_the_pixels_that_cant_be_reached()
    {
        var map = new MapDefinition
        {
            Name = "Reach",
            Image = "map.png",
            MetresPerPixel = 1,
            Fields = [Field(1, "Road side", Rect(0, 0, 20, 10)), Field(2, "Cut off", Rect(40, 0, 50, 10))],
            RoadNodes = [Node(1, 0, 15), Node(2, 30, 15)],
            RoadSegments = [Segment(1, 1, 2)],
            Farmyards = [Farmyard(1, "Home", 1)],
            Entrances = [PointEntrance(1, 1, 2)],
        };

        var check = Check(map, 60, 20);

        Assert.Equal(100, check.Unreachable.PixelCount);
        Assert.True(check.Unreachable.Contains(45, 5));
        Assert.False(check.Unreachable.Contains(5, 5));
    }

    [Fact]
    public void Overlapping_fields_that_cant_be_reached_are_reported_once_per_pixel()
    {
        var map = new MapDefinition
        {
            Name = "Overlap",
            Image = "map.png",
            MetresPerPixel = 1,
            Fields = [Field(1, "A", Rect(0, 0, 20, 10)), Field(2, "B", Rect(10, 0, 30, 10))],
        };

        var check = Check(map, 40, 20);

        Assert.Equal(300, check.Unreachable.PixelCount);
    }
}
