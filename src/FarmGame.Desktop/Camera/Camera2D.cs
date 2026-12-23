using Microsoft.Xna.Framework;

namespace FarmGame.Desktop.Camera;

/// <summary>
/// 2D camera over the world raster. World units are map pixels; <see cref="Zoom"/> is screen pixels
/// per map pixel. Pure maths, no graphics device, so it is unit-testable.
/// </summary>
public sealed class Camera2D
{
    public const float MaxZoom = 32f;

    private Vector2 _position;
    private float _zoom = 1f;

    /// <summary>World extent the camera may look at (the map).</summary>
    public Vector2 WorldSizePx { get; }

    public Point ViewportSizePx { get; private set; }

    /// <summary>World point shown at the centre of the screen.</summary>
    public Vector2 Position
    {
        get => _position;
        set => _position = Vector2.Clamp(value, Vector2.Zero, WorldSizePx);
    }

    public float Zoom
    {
        get => _zoom;
        set => _zoom = MathHelper.Clamp(value, MinZoom, MaxZoom);
    }

    /// <summary>Lowest zoom: the whole map fits on screen with room to spare.</summary>
    public float MinZoom => MathF.Min(0.5f * FitZoom, 1f);

    /// <summary>Zoom at which the whole map just fits the viewport.</summary>
    public float FitZoom => MathF.Min(ViewportSizePx.X / WorldSizePx.X, ViewportSizePx.Y / WorldSizePx.Y);

    public Camera2D(Vector2 worldSizePx, Point viewportSizePx)
    {
        if (worldSizePx.X <= 0 || worldSizePx.Y <= 0) throw new ArgumentOutOfRangeException(nameof(worldSizePx));
        WorldSizePx = worldSizePx;
        SetViewport(viewportSizePx);
        FitToWorld();
    }

    public void SetViewport(Point viewportSizePx)
    {
        ViewportSizePx = new Point(Math.Max(1, viewportSizePx.X), Math.Max(1, viewportSizePx.Y));
        Zoom = _zoom; // re-clamp: MinZoom depends on viewport
    }

    public void FitToWorld()
    {
        Position = WorldSizePx / 2f;
        Zoom = FitZoom;
    }

    /// <summary>World → screen transform for SpriteBatch.</summary>
    public Matrix Transform =>
        Matrix.CreateTranslation(-_position.X, -_position.Y, 0f) *
        Matrix.CreateScale(_zoom, _zoom, 1f) *
        Matrix.CreateTranslation(ViewportSizePx.X / 2f, ViewportSizePx.Y / 2f, 0f);

    public Vector2 ScreenToWorld(Vector2 screen) => (screen - ViewportCentre) / _zoom + _position;

    public Vector2 WorldToScreen(Vector2 world) => (world - _position) * _zoom + ViewportCentre;

    /// <summary>Moves the camera by a distance measured in screen pixels (e.g. a mouse drag).</summary>
    public void PanScreen(Vector2 screenDelta) => Position = _position + screenDelta / _zoom;

    /// <summary>Zooms by <paramref name="factor"/> keeping the world point under <paramref name="screenAnchor"/> fixed.</summary>
    public void ZoomAt(Vector2 screenAnchor, float factor)
    {
        var anchorWorld = ScreenToWorld(screenAnchor);
        Zoom = _zoom * factor;
        Position = anchorWorld - (screenAnchor - ViewportCentre) / _zoom;
    }

    /// <summary>The part of the world currently on screen, in map pixels (not clipped to the map).</summary>
    public RectangleF VisibleWorldBounds
    {
        get
        {
            var half = new Vector2(ViewportSizePx.X, ViewportSizePx.Y) / (2f * _zoom);
            return new RectangleF(_position - half, half * 2f);
        }
    }

    private Vector2 ViewportCentre => new(ViewportSizePx.X / 2f, ViewportSizePx.Y / 2f);
}

public readonly record struct RectangleF(Vector2 Min, Vector2 Size)
{
    public Vector2 Max => Min + Size;

    public bool Intersects(float x, float y, float width, float height) =>
        x < Max.X && x + width > Min.X && y < Max.Y && y + height > Min.Y;
}
