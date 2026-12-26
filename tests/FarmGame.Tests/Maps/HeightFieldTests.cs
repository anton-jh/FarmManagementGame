using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using static FarmGame.Tests.TestMaps;

namespace FarmGame.Tests.Maps;

public sealed class HeightFieldTests : IDisposable
{
    private static readonly HeightSource Source = new("heights.r16", 8, -5, 0.01);

    private readonly DirectoryInfo _tempDir = Directory.CreateTempSubdirectory("farmgame-tests-");

    public void Dispose() => _tempDir.Delete(recursive: true);

    [Fact]
    public void Encoded_heights_read_back_and_are_straight_between_grid_points()
    {
        // A 20 × 10 px map needs 4 × 3 heights at 8 px spacing.
        var metres = Enumerable.Range(0, 12).Select(i => i * 1.5f - 5).ToArray();
        var heights = HeightField.Decode(Source, 20, 10, HeightField.Encode(Source, metres));

        Assert.Equal((4, 3), (heights.Columns, heights.Rows));
        for (var i = 0; i < metres.Length; i++) Assert.Equal(metres[i], heights.At(i % 4, i / 4), 3);
        Assert.Equal((metres[0] + metres[1] + metres[4] + metres[5]) / 4, heights.HeightAt(4, 4), 3);
        Assert.Equal(metres[0], heights.HeightAt(-10, -10), 3);
    }

    [Fact]
    public void A_height_that_doesnt_fit_is_refused() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => HeightField.Encode(Source, [-6f]));

    [Fact]
    public void A_map_without_heights_is_flat()
    {
        var header = MapLoader.ReadHeader(TestImages.WriteMap(_tempDir.FullName, "Flat", 20, 10));
        Assert.Equal(0, MapLoader.LoadHeights(header).HeightAt(13, 7));
    }

    [Fact]
    public void A_heights_file_of_the_wrong_size_or_missing_is_refused_naming_it()
    {
        var path = TestImages.WriteMap(_tempDir.FullName, "Hilly", 20, 10);
        (MapDefinition.LoadFile(path) with { Heights = Source }).SaveFile(path);
        var header = MapLoader.ReadHeader(path);

        Assert.Equal("The heights 'heights.r16' couldn't be read.", Assert.Throws<MapLoadException>(() => MapLoader.LoadHeights(header)).Reason);
        File.WriteAllBytes(Path.Combine(_tempDir.FullName, "heights.r16"), new byte[10]);
        Assert.Equal("The heights 'heights.r16' can't be used. It should be 24 bytes for this map, but is 10.",
            Assert.Throws<MapLoadException>(() => MapLoader.LoadHeights(header)).Reason);
    }

    [Fact]
    public void A_new_map_gets_its_own_copy_of_the_heights()
    {
        var path = TestImages.WriteMap(Path.Combine(_tempDir.FullName, "source"), "Hilly", 20, 10);
        var heightsPath = Path.Combine(_tempDir.FullName, "source", "h.bin");
        File.WriteAllBytes(heightsPath, HeightField.Encode(Source, new float[12]));
        var definition = MapDefinition.LoadFile(path) with { Heights = Source with { File = "h.bin" } };
        var library = new MapLibrary(Path.Combine(_tempDir.FullName, "maps"));

        var id = library.Create(definition, Path.Combine(_tempDir.FullName, "source", "map.bmp"), heightsPath);

        Assert.Equal(0, MapLoader.LoadHeights(MapLoader.ReadHeader(library.DefinitionPath(id))).HeightAt(5, 5), 3);
        Assert.Throws<ArgumentException>(() => library.Create(definition, Path.Combine(_tempDir.FullName, "source", "map.bmp")));
    }

    [Fact]
    public void Scenery_and_heights_survive_a_round_trip()
    {
        var definition = new MapDefinition
        {
            Name = "Test",
            Image = "map.png",
            Heights = Source,
            Woods = ValueList.Of(new Wood(new WoodId(1), Rect(0, 0, 10, 10))),
            Watercourses = ValueList.Of(new Watercourse(new WatercourseId(1), Ring((0, 0), (20, 10)), 4.5)),
            Buildings = ValueList.Of(new Building(new BuildingId(1), BuildingKind.Silo, new PixelPoint(2, 3), 4, 4, 12)),
        };
        Assert.Equal(definition, MapDefinition.Parse(definition.ToJson(), "test"));
    }

    [Fact]
    public void Broken_scenery_is_refused()
    {
        var map = new MapDefinition { Name = "Test", Image = "map.png" };
        Assert.Equal("Wood 1 has fewer than 3 corners.", (map with { Woods = ValueList.Of(new Wood(new WoodId(1), Ring((0, 0), (1, 1)))) }).Validate());
        Assert.Equal("Watercourse 1 must have a positive width, got 0 m.",
            (map with { Watercourses = ValueList.Of(new Watercourse(new WatercourseId(1), Ring((0, 0), (1, 1)), 0)) }).Validate());
        Assert.Equal("Building 1 covers no ground.",
            (map with { Buildings = ValueList.Of(new Building(new BuildingId(1), BuildingKind.Barn, new PixelPoint(0, 0), 0, 5, 5)) }).Validate());
        Assert.Equal("Building 1 has a point at (25, 5), outside the 20×10 image.",
            (map with { Buildings = ValueList.Of(new Building(new BuildingId(1), BuildingKind.Barn, new PixelPoint(15, 0), 10, 5, 5)) }).ValidateAgainstImage(20, 10));
        Assert.Equal("'heights.spacingPx' must be a positive number, got 0.", (map with { Heights = Source with { SpacingPx = 0 } }).Validate());
    }
}
