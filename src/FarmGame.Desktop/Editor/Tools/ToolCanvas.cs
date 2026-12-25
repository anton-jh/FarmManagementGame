using FarmGame.Core.Maps.Content;
using FarmGame.Desktop.Camera;
using FarmGame.Desktop.Editor.Model;
using FarmGame.Desktop.Map.Overlays;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Editor.Tools;

/// <summary>Draws tool feedback over the map in screen space, from map positions. Used inside an open sprite batch.</summary>
public sealed class ToolCanvas(Texture2D pixel)
{
    private SpriteBatch _spriteBatch = null!;
    private Camera2D _camera = null!;
    private Rectangle _screen;

    public void Begin(SpriteBatch spriteBatch, Camera2D camera)
    {
        _spriteBatch = spriteBatch;
        _camera = camera;
        _screen = new Rectangle(0, 0, camera.ViewportSizePx.X, camera.ViewportSizePx.Y);
    }

    public void Line(Vector2 a, Vector2 b, float thicknessPx, Color colour) =>
        ScreenLines.Line(_spriteBatch, pixel, _screen, _camera.WorldToScreen(a), _camera.WorldToScreen(b), thicknessPx, colour);

    public void Line(PixelPoint a, PixelPoint b, float thicknessPx, Color colour) => Line(ToVector(a), ToVector(b), thicknessPx, colour);

    public void Polyline(IReadOnlyList<PixelPoint> points, bool closed, float thicknessPx, Color colour)
    {
        for (var i = 1; i < points.Count; i++) Line(points[i - 1], points[i], thicknessPx, colour);
        if (closed && points.Count > 2) Line(points[^1], points[0], thicknessPx, colour);
    }

    public void Square(PixelPoint at, float sizePx, Color colour) => ScreenLines.Square(_spriteBatch, pixel, _camera.WorldToScreen(ToVector(at)), sizePx, colour);

    /// <summary>A square outline, for points that can be picked up.</summary>
    public void Handle(PixelPoint at, float sizePx, Color colour)
    {
        var centre = _camera.WorldToScreen(ToVector(at));
        var half = sizePx / 2;
        var tl = centre + new Vector2(-half, -half);
        var tr = centre + new Vector2(half, -half);
        var bl = centre + new Vector2(-half, half);
        var br = centre + new Vector2(half, half);
        ScreenLines.Line(_spriteBatch, pixel, _screen, tl, tr, EditorStyle.HandleOutlineThicknessPx, colour);
        ScreenLines.Line(_spriteBatch, pixel, _screen, tr, br, EditorStyle.HandleOutlineThicknessPx, colour);
        ScreenLines.Line(_spriteBatch, pixel, _screen, br, bl, EditorStyle.HandleOutlineThicknessPx, colour);
        ScreenLines.Line(_spriteBatch, pixel, _screen, bl, tl, EditorStyle.HandleOutlineThicknessPx, colour);
    }

    /// <summary>Shows where a point would go and what it snapped to.</summary>
    public void SnapMarker(Snap snap)
    {
        switch (snap.Kind)
        {
            case SnapKind.Point:
                Square(snap.Point, EditorStyle.SnapMarkerSizePx, EditorStyle.SnapColour);
                break;
            case SnapKind.Edge:
                Handle(snap.Point, EditorStyle.SnapMarkerSizePx, EditorStyle.SnapColour);
                break;
            default:
                Square(snap.Point, EditorStyle.CursorMarkerSizePx, EditorStyle.DrawingColour);
                break;
        }
    }

    public static Vector2 ToVector(PixelPoint p) => new(p.X, p.Y);
}
