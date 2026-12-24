using System.Text;
using FarmGame.Core.Maps;
using FarmGame.Core.World;
using FarmGame.Desktop.Camera;
using FarmGame.Desktop.Hud;
using Microsoft.Xna.Framework;

namespace FarmGame.Tests.Hud;

public class HudTextTests
{
    private static readonly WorldMap World = new("Test Farm", 4096, 4096, 1.0);
    private static readonly FieldLayer NoFields = new([], 4096, 4096);
    private static readonly FieldLayer OneField = new([TestMaps.Field(1, "North", TestMaps.Rect(0, 0, 2000, 2000))], 4096, 4096);

    private static Camera2D NewCamera() => new(new Vector2(4096, 4096), new Point(1600, 900));

    [Theory]
    [InlineData(0.9, 1)]
    [InlineData(120, 100)]
    [InlineData(170, 200)]
    [InlineData(400, 500)]
    [InlineData(800, 1000)]
    [InlineData(0.05, 0.05)]
    public void Scale_bar_picks_round_distances(double approxMetres, double expected)
    {
        Assert.Equal(expected, HudText.NiceDistance(approxMetres), 6);
    }

    [Fact]
    public void Info_shows_cursor_pixel_and_metres()
    {
        var camera = NewCamera();
        var text = new StringBuilder();
        HudText.WriteInfo(text, camera, World, NoFields, camera.WorldToScreen(new Vector2(100.5f, 200.5f)), 60);

        Assert.Contains("Test Farm", text.ToString());
        Assert.Contains("Cursor pixel (100, 200)", text.ToString());
    }

    [Fact]
    public void Info_names_the_field_under_the_cursor_with_its_area()
    {
        var camera = NewCamera();
        var text = new StringBuilder();
        HudText.WriteInfo(text, camera, World, OneField, camera.WorldToScreen(new Vector2(150.5f, 150.5f)), 60);

        Assert.Contains("North   400.00 ha", text.ToString());
    }

    [Fact]
    public void Info_reports_cursor_off_map()
    {
        var camera = NewCamera();
        var text = new StringBuilder();
        HudText.WriteInfo(text, camera, World, NoFields, camera.WorldToScreen(new Vector2(-10, -10)), 60);
        Assert.Contains("Cursor off map", text.ToString());
    }

    [Theory]
    [InlineData(500, "500 m")]
    [InlineData(2000, "2 km")]
    [InlineData(0.5, "0.5 m")]
    public void Distance_label_switches_to_km(double metres, string expected)
    {
        var text = new StringBuilder();
        HudText.WriteDistance(text, metres);
        Assert.Equal(expected, text.ToString());
    }

    [Fact]
    public void Writing_hud_text_allocates_nothing_once_warmed_up()
    {
        var camera = NewCamera();
        var info = new StringBuilder(256);
        var label = new StringBuilder(16);
        HudText.WriteInfo(info, camera, World, OneField, new Vector2(400, 300), 59.94);
        HudText.WriteDistance(label, 1234.5);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            HudText.WriteInfo(info, camera, World, OneField, new Vector2(400 + i % 50, 300), 59.94 + i % 3);
            HudText.WriteInfo(info, camera, World, NoFields, null, 60);
            HudText.WriteDistance(label, 50 + i);
        }
        var allocatedBytes = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocatedBytes);
    }
}
