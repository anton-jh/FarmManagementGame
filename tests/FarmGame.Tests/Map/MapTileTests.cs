using FarmGame.Core.Maps;
using FarmGame.Desktop.Map;
using Microsoft.Xna.Framework;

namespace FarmGame.Tests.Map;

public sealed class MapTileTests : IDisposable
{
    private readonly DirectoryInfo _tempDir = Directory.CreateTempSubdirectory("farmgame-tiles-");

    public void Dispose() => _tempDir.Delete(recursive: true);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1024, 1024)]
    [InlineData(1025, 3000)]
    [InlineData(4096, 100)]
    public void Tiles_cover_the_image_exactly_once(int width, int height)
    {
        var covered = new int[width * height];
        foreach (var tile in MapTileData.TileBounds(width, height))
        {
            Assert.InRange(tile.Width, 1, MapTileData.TileSizePx);
            Assert.InRange(tile.Height, 1, MapTileData.TileSizePx);
            for (var y = tile.Top; y < tile.Bottom; y++)
            for (var x = tile.Left; x < tile.Right; x++)
                covered[y * width + x]++;
        }
        Assert.All(covered, count => Assert.Equal(1, count));
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(2, 1, 2)]
    [InlineData(1024, 1024, 11)]
    [InlineData(1000, 3, 10)]
    public void Mip_level_count_halves_down_to_one_pixel(int width, int height, int expected)
    {
        Assert.Equal(expected, MapTileData.MipLevelCount(width, height));
    }

    [Fact]
    public void Prepared_tile_holds_its_pixels_and_a_full_mip_chain()
    {
        var rgba = new byte[6 * 4 * 4];
        for (var i = 0; i < rgba.Length; i += 4) (rgba[i], rgba[i + 1], rgba[i + 2], rgba[i + 3]) = ((byte)(i / 4), 0, 0, 255);
        var image = new RasterImage(6, 4, rgba);

        var tile = MapTileData.Prepare(image, new Rectangle(2, 1, 3, 2));

        Assert.Equal(MapTileData.MipLevelCount(3, 2), tile.Levels.Count);
        Assert.Equal(new Color(1 * 6 + 2, 0, 0, 255), tile.Levels[0][0]);
        Assert.Equal(new Color(2 * 6 + 4, 0, 0, 255), tile.Levels[0][5]);
        Assert.Single(tile.Levels[^1]);
    }

    [Fact]
    public void Producer_prepares_every_tile_in_order()
    {
        var path = TestImages.WriteMap(_tempDir.FullName, "Tiles", 1500, 20);
        using var producer = new MapTileProducer(path, TestMaps.Rules);

        var tiles = DrainUntilFinished(producer);

        Assert.Null(producer.Failure);
        Assert.Equal(1500, producer.Map!.Header.WidthPx);
        Assert.Equal(MapTileData.TileBounds(1500, 20), tiles.Select(t => t.Bounds));
        Assert.Equal(producer.TileCount, tiles.Count);
    }

    [Fact]
    public void Producer_reports_a_map_that_cannot_be_loaded()
    {
        File.WriteAllText(Path.Combine(_tempDir.FullName, "map.json"), """{ "formatVersion": 1, "name": "x", "image": "gone.png" }""");
        using var producer = new MapTileProducer(Path.Combine(_tempDir.FullName, "map.json"), TestMaps.Rules);

        Assert.Empty(DrainUntilFinished(producer));

        var failure = Assert.IsType<MapLoadException>(producer.Failure);
        Assert.Equal("The image 'gone.png' doesn't exist.", failure.Reason);
        Assert.Null(producer.Map);
    }

    [Fact]
    public void Producer_stops_when_disposed()
    {
        var path = TestImages.WriteMap(_tempDir.FullName, "Wide", 6 * MapTileData.TileSizePx, 1); // more tiles than the queue holds
        var producer = new MapTileProducer(path, TestMaps.Rules);
        producer.Dispose(); // nobody reads the queue, so without cancelling it would wait forever

        SpinWait.SpinUntil(() => producer.IsFinished, TimeSpan.FromSeconds(30));

        Assert.True(producer.IsFinished);
        Assert.Null(producer.Failure);
    }

    private static List<MapTileData> DrainUntilFinished(MapTileProducer producer)
    {
        var tiles = new List<MapTileData>();
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            while (producer.Tiles.TryRead(out var tile)) tiles.Add(tile);
            if (producer.IsFinished && !producer.Tiles.TryPeek(out _)) return tiles;
            Thread.Sleep(1);
        }
        throw new TimeoutException("The producer didn't finish.");
    }
}
