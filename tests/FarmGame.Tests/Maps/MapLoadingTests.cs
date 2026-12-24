using System.Buffers.Binary;
using FarmGame.Core.Maps;
using FarmGame.Core.World;

namespace FarmGame.Tests.Maps;

public sealed class MapLoadingTests : IDisposable
{
    private const string Source = "test/map.json";
    private readonly DirectoryInfo _tempDir = Directory.CreateTempSubdirectory("farmgame-tests-");

    public void Dispose() => _tempDir.Delete(recursive: true);

    [Fact]
    public void Parse_reads_fields_case_insensitively_with_comments()
    {
        var definition = MapDefinition.Parse("""
            {
              // comments are allowed in map files
              "formatVersion": 1,
              "Name": "Test",
              "image": "test.png",
              "metresPerPixel": 0.5,
            }
            """, Source);

        Assert.Equal("Test", definition.Name);
        Assert.Equal("test.png", definition.Image);
        Assert.Equal(0.5, definition.MetresPerPixel);
    }

    [Fact]
    public void Parse_leaves_the_scale_unset_when_it_is_missing()
    {
        var definition = MapDefinition.Parse("""{ "formatVersion": 1, "name": "Test", "image": "a.png" }""", Source);
        Assert.Null(definition.MetresPerPixel);
    }

    [Theory]
    [InlineData("""{ "formatVersion": 1, "image": "a.png" }""", "'name' is missing.")]
    [InlineData("""{ "formatVersion": 1, "name": "Test" }""", "'image' is missing.")]
    [InlineData("""{ "formatVersion": 1, "name": "Test", "image": "a.png", "metresPerPixel": 0 }""", "'metresPerPixel' must be a positive number, got 0.")]
    [InlineData("""{ "formatVersion": 1, "name": "Test", "image": "a.png", "metresPerPixel": -2.5 }""", "'metresPerPixel' must be a positive number, got -2.5.")]
    [InlineData("""{ "name": "Test", "image": "a.png" }""", "The map has no format version, so it was made by an older version of the game and can't be opened.")]
    [InlineData("""{ "formatVersion": 99, "name": "Test", "image": "a.png" }""", "The map is in format version 99; this version of the game reads version 1.")]
    [InlineData("null", "The file is empty.")]
    public void Parse_rejects_invalid_definitions_naming_file_and_value(string json, string reason)
    {
        var ex = Assert.Throws<MapLoadException>(() => MapDefinition.Parse(json, Source));
        Assert.Equal(Source, ex.FilePath);
        Assert.Equal(reason, ex.Reason);
    }

    [Fact]
    public void Parse_reports_the_line_of_malformed_json()
    {
        var ex = Assert.Throws<MapLoadException>(() => MapDefinition.Parse("{\n  \"name\": \"x\",\n  oops\n}", Source));
        Assert.Equal("The file isn't valid map JSON (line 3).", ex.Reason);
    }

    [Fact]
    public void Definition_round_trips_through_json()
    {
        var original = new MapDefinition { Name = "Round trip", Image = "x.png", MetresPerPixel = 2 };
        Assert.Equal(original, MapDefinition.Parse(original.ToJson(), Source));
    }

    [Fact]
    public void Map_loads_with_image_size_scale_and_pixels()
    {
        TestImages.WriteBmp(Path.Combine(_tempDir.FullName, "small.bmp"), 5, 3, (x, y) => ((byte)(x * 50), (byte)(y * 100), 7));
        var map = MapLoader.Load(WriteDefinition("small.bmp"), TestMaps.Rules);

        Assert.Equal(5, map.Map.Header.WidthPx);
        Assert.Equal(3, map.Map.Header.HeightPx);
        var i = (2 * 5 + 4) * 4; // pixel (4, 2)
        Assert.Equal(new byte[] { 200, 200, 7, 255 }, map.Imagery.Rgba[i..(i + 4)]);
    }

    [Fact]
    public void Header_reads_the_image_size_without_decoding()
    {
        TestImages.WriteBmp(Path.Combine(_tempDir.FullName, "small.bmp"), 7, 2, (_, _) => (1, 2, 3));
        var header = MapLoader.ReadHeader(WriteDefinition("small.bmp"));

        Assert.Equal("Test", header.Definition.Name);
        Assert.Equal((7, 2), (header.WidthPx, header.HeightPx));
        Assert.Equal(Path.Combine(_tempDir.FullName, "small.bmp"), header.ImagePath);
    }

    [Fact]
    public void Missing_definition_is_reported_plainly()
    {
        var path = Path.Combine(_tempDir.FullName, "map.json");
        var ex = Assert.Throws<MapLoadException>(() => MapLoader.Load(path, TestMaps.Rules));
        Assert.Equal(path, ex.FilePath);
        Assert.Equal("The file doesn't exist.", ex.Reason);
    }

    [Fact]
    public void Missing_image_is_reported_plainly()
    {
        var path = WriteDefinition("missing.png");
        var ex = Assert.Throws<MapLoadException>(() => MapLoader.Load(path, TestMaps.Rules));
        Assert.Equal("The image 'missing.png' doesn't exist.", ex.Reason);
    }

    [Fact]
    public void Unreadable_image_is_reported_plainly()
    {
        File.WriteAllBytes(Path.Combine(_tempDir.FullName, "noise.png"), [1, 2, 3, 4, 5, 6, 7, 8]);
        var ex = Assert.Throws<MapLoadException>(() => MapLoader.Load(WriteDefinition("noise.png"), TestMaps.Rules));
        Assert.Equal("The image 'noise.png' can't be used. It isn't a supported image, or it has more than 268,435,456 pixels.", ex.Reason);
    }

    [Fact]
    public void Too_large_image_is_rejected_before_decoding()
    {
        // Header only, RGB: 17000×17000 is above the pixel limit but within stb_image's own byte limit.
        File.WriteAllBytes(Path.Combine(_tempDir.FullName, "huge.png"), PngHeader(17_000, 17_000, PngColourType.Rgb));
        var ex = Assert.Throws<MapLoadException>(() => MapLoader.Load(WriteDefinition("huge.png"), TestMaps.Rules));
        Assert.Equal("The image 'huge.png' can't be used. It is 17000×17000 px; at most 268,435,456 pixels are supported.", ex.Reason);
    }

    [Fact]
    public void Pixel_limit_matches_the_decoders_limit()
    {
        Assert.Equal(16384 * 16384, RasterImage.MaxPixelCount);

        // stb_image accepts the header of an RGBA image this size, and refuses one row more.
        using var atLimit = new MemoryStream(PngHeader(16384, 16384, PngColourType.Rgba));
        Assert.NotNull(StbImageSharp.ImageInfo.FromStream(atLimit));
        using var overLimit = new MemoryStream(PngHeader(16384, 16385, PngColourType.Rgba));
        Assert.Null(StbImageSharp.ImageInfo.FromStream(overLimit));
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

    private string WriteDefinition(string image)
    {
        var path = Path.Combine(_tempDir.FullName, "map.json");
        File.WriteAllText(path, new MapDefinition { Name = "Test", Image = image }.ToJson());
        return path;
    }

    private enum PngColourType : byte { Rgb = 2, Rgba = 6 }

    /// <summary>PNG signature, IHDR and an empty IDAT chunk: stb_image reads the size from this, no pixel data.</summary>
    private static byte[] PngHeader(int width, int height, PngColourType colourType)
    {
        var bytes = new byte[8 + (4 + 4 + 13 + 4) + (4 + 4 + 4)];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(bytes, 0);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(8), 13);
        "IHDR"u8.CopyTo(bytes.AsSpan(12));
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16), width);
        BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20), height);
        bytes[24] = 8; // bit depth
        bytes[25] = (byte)colourType;
        "IDAT"u8.CopyTo(bytes.AsSpan(37));
        return bytes;
    }
}
