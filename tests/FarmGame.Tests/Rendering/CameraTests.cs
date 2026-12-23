using FarmGame.Desktop.Rendering;
using FarmGame.Desktop.UI;
using Microsoft.Xna.Framework;

namespace FarmGame.Tests.Rendering;

public class CameraTests
{
    private static Camera2D NewCamera() => new(new Vector2(4096, 4096), new Point(1600, 900));

    [Fact]
    public void Starts_fitted_and_centred()
    {
        var camera = NewCamera();
        Assert.Equal(new Vector2(2048, 2048), camera.Position);
        Assert.Equal(900f / 4096f, camera.Zoom, 5);
    }

    [Fact]
    public void Screen_and_world_conversion_are_inverse()
    {
        var camera = NewCamera();
        camera.Zoom = 3.7f;
        camera.Position = new Vector2(1000, 3000);
        var screen = new Vector2(123, 456);
        var roundTrip = camera.WorldToScreen(camera.ScreenToWorld(screen));
        Assert.Equal(screen.X, roundTrip.X, 3);
        Assert.Equal(screen.Y, roundTrip.Y, 3);
    }

    [Fact]
    public void Transform_matches_WorldToScreen()
    {
        var camera = NewCamera();
        camera.Zoom = 2.5f;
        camera.Position = new Vector2(700, 800);
        var world = new Vector2(750, 760);
        var viaMatrix = Vector2.Transform(world, camera.Transform);
        var direct = camera.WorldToScreen(world);
        Assert.Equal(direct.X, viaMatrix.X, 3);
        Assert.Equal(direct.Y, viaMatrix.Y, 3);
    }

    [Fact]
    public void ZoomAt_keeps_the_point_under_the_cursor_fixed()
    {
        var camera = NewCamera();
        camera.Zoom = 1f;
        var cursor = new Vector2(1200, 300);
        var before = camera.ScreenToWorld(cursor);
        camera.ZoomAt(cursor, 4f);
        var after = camera.ScreenToWorld(cursor);
        Assert.Equal(4f, camera.Zoom, 5);
        Assert.Equal(before.X, after.X, 2);
        Assert.Equal(before.Y, after.Y, 2);
    }

    [Fact]
    public void Zoom_and_position_are_clamped()
    {
        var camera = NewCamera();
        camera.Zoom = 10_000f;
        Assert.Equal(Camera2D.MaxZoom, camera.Zoom);
        camera.Zoom = 0.000_1f;
        Assert.Equal(camera.MinZoom, camera.Zoom);
        camera.Position = new Vector2(-50, 99_999);
        Assert.Equal(new Vector2(0, 4096), camera.Position);
    }

    [Fact]
    public void Pan_moves_by_screen_distance_divided_by_zoom()
    {
        var camera = NewCamera();
        camera.Zoom = 4f;
        camera.Position = new Vector2(2000, 2000);
        camera.PanScreen(new Vector2(400, -200));
        Assert.Equal(new Vector2(2100, 1950), camera.Position);
    }

    [Fact]
    public void Visible_bounds_cover_the_viewport()
    {
        var camera = NewCamera();
        camera.Zoom = 2f;
        camera.Position = new Vector2(1000, 1000);
        var view = camera.VisibleWorldBounds;
        Assert.Equal(new Vector2(600, 775), view.Min);
        Assert.Equal(new Vector2(1400, 1225), view.Max);
        Assert.True(view.Intersects(1300, 1200, 1024, 1024));
        Assert.False(view.Intersects(1400, 0, 1024, 1024));
    }

    [Theory]
    [InlineData(0.9, 1)]
    [InlineData(120, 100)]
    [InlineData(170, 200)]
    [InlineData(400, 500)]
    [InlineData(800, 1000)]
    [InlineData(0.05, 0.05)]
    public void Scale_bar_picks_round_distances(double approx, double expected)
    {
        Assert.Equal(expected, Hud.NiceDistance(approx), 6);
    }
}
