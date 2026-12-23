using FarmGame.Core.World;

namespace FarmGame.Tests.World;

public class MapLoadingTests
{
    [Fact]
    public void Parse_reads_fields_case_insensitively_with_comments()
    {
        var definition = MapDefinition.Parse("""
            {
              // comments are allowed in map files
              "Name": "Test",
              "image": "test.png",
              "metresPerPixel": 0.5,
            }
            """);

        Assert.Equal("Test", definition.Name);
        Assert.Equal("test.png", definition.Image);
        Assert.Equal(0.5, definition.MetresPerPixel);
    }

    [Fact]
    public void Parse_defaults_to_one_metre_per_pixel()
    {
        var definition = MapDefinition.Parse("""{ "name": "Test", "image": "a.png" }""");
        Assert.Equal(1.0, definition.MetresPerPixel);
    }

    [Theory]
    [InlineData("""{ "image": "a.png" }""")]
    [InlineData("""{ "name": "Test" }""")]
    [InlineData("""{ "name": "Test", "image": "a.png", "metresPerPixel": 0 }""")]
    [InlineData("""{ "name": "Test", "image": "a.png", "metresPerPixel": -2 }""")]
    public void Parse_rejects_invalid_definitions(string json)
    {
        Assert.ThrowsAny<Exception>(() => MapDefinition.Parse(json));
    }

    [Fact]
    public void Definition_round_trips_through_json()
    {
        var original = new MapDefinition { Name = "Round trip", Image = "x.png", MetresPerPixel = 2 };
        Assert.Equal(original, MapDefinition.Parse(original.ToJson()));
    }

    [Fact]
    public void Placeholder_map_loads_with_image_size_and_scale()
    {
        var path = Path.Combine(RepoRoot(), "maps", "placeholder", "map.json");
        var map = MapLoader.Load(path);

        Assert.Equal(map.Imagery.Width, map.World.Width);
        Assert.Equal(map.Imagery.Height, map.World.Height);
        Assert.Equal((long)map.World.Width * map.World.Height * 4, map.Imagery.Rgba.LongLength);
        Assert.True(map.World.MetresPerPixel > 0);
    }

    [Fact]
    public void Missing_map_reports_path()
    {
        var ex = Assert.Throws<FileNotFoundException>(() => MapLoader.Load("does/not/exist/map.json"));
        Assert.Contains("map.json", ex.Message);
    }

    [Fact]
    public void World_map_converts_pixels_to_metres_and_area()
    {
        var world = new WorldMap("w", 2000, 1000, 0.5);
        Assert.Equal(1000, world.WidthMetres);
        Assert.Equal(500, world.HeightMetres);
        Assert.Equal(50, world.AreaHectares);
        Assert.True(world.Contains(0, 0));
        Assert.True(world.Contains(1999, 999));
        Assert.False(world.Contains(2000, 0));
        Assert.False(world.Contains(-1, 0));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "FarmGame.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}
