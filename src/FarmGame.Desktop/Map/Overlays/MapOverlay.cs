using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;
using FarmGame.Desktop.Camera;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Map.Overlays;

/// <summary>
/// Draws a map's content over its imagery: field fills and outlines, roads, boundaries, entrances, farmyards
/// and labels. Everything is prepared in <see cref="Update"/>, which only rebuilds the fills of fields that changed;
/// drawing allocates nothing.
/// </summary>
public sealed class MapOverlay(GraphicsDevice device, UiStyle ui) : IDisposable
{
    private readonly UiStyle _ui = ui;
    private readonly FieldFills _fills = new(device);
    private readonly PixelMeshRenderer _meshRenderer = new(device);
    private Vector2[][] _fieldRings = [];
    private (Vector2 A, Vector2 B, float WidthPx)[] _roads = [];
    private Vector2[][] _boundaries = [];
    private Vector2[] _pointEntrances = [];
    private Vector2[][] _sectionEntrances = [];
    private Label[] _farmyards = [];
    private Label[] _fieldLabels = [];

    private readonly record struct Label(string Text, Vector2 WorldPosition, Vector2 SizePx, float MinWorldWidthPx);

    /// <param name="fields">The definition's fields, worked out.</param>
    public void Update(MapDefinition definition, FieldLayer fields)
    {
        var roads = definition.Roads();
        var metresPerPixel = definition.MetresPerPixel;

        _fills.Update(fields);
        _fieldRings = definition.Fields
            .SelectMany(f => f.Parts)
            .SelectMany(p => p.Islands.Prepend(p.Outer))
            .Select(ring => ring.Select(ToVector).ToArray())
            .ToArray();
        _roads = roads.Segments
            .Select(s => (ToVector(roads.Node(s.From).Position), ToVector(roads.Node(s.To).Position),
                metresPerPixel is { } mpp ? (float)(s.WidthMetres / mpp) : 0f))
            .ToArray();
        _boundaries = definition.Boundaries.Select(b => b.Points.Select(ToVector).ToArray()).ToArray();
        _pointEntrances = definition.Entrances.OfType<PointEntrance>().Select(e => ToVector(roads.Node(e.Node).Position)).ToArray();
        _sectionEntrances = metresPerPixel is { } scale
            ? definition.Entrances.OfType<SectionEntrance>()
                .Select(e => ChainPath.Resolve(roads, e)!.Polyline(e.StartMetres / scale, e.EndMetres / scale).Select(p => new Vector2((float)p.X, (float)p.Y)).ToArray())
                .ToArray()
            : [];
        _farmyards = definition.Farmyards
            .Select(y => MakeLabel(y.Name, ToVector(roads.Node(y.Node).Position), 0))
            .ToArray();
        _fieldLabels = fields.Fields
            .Where(f => !f.Pixels.IsEmpty)
            .Select(f => MakeLabel(f.Field.Name, LabelPoint(f.Pixels), f.Pixels.Right - f.Pixels.Left))
            .ToArray();
    }

    public bool Visible { get; set; } = true;

    public void Draw(SpriteBatch spriteBatch, Camera2D camera)
    {
        if (!Visible) return;
        _meshRenderer.Draw(camera, _fills.Meshes);

        var screen = new Rectangle(0, 0, camera.ViewportSizePx.X, camera.ViewportSizePx.Y);
        var pixel = _ui.Pixel;
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        foreach (var ring in _fieldRings) DrawPolyline(spriteBatch, camera, screen, ring, closed: true, OverlayStyle.FieldOutlineThicknessPx, OverlayStyle.FieldOutlineColour);
        foreach (var boundary in _boundaries) DrawPolyline(spriteBatch, camera, screen, boundary, closed: false, OverlayStyle.BoundaryThicknessPx, OverlayStyle.BoundaryColour);
        foreach (var (a, b, widthPx) in _roads)
            ScreenLines.Line(spriteBatch, pixel, screen, camera.WorldToScreen(a), camera.WorldToScreen(b),
                MathF.Max(OverlayStyle.MinRoadThicknessPx, widthPx * camera.Zoom), OverlayStyle.RoadColour);
        foreach (var section in _sectionEntrances) DrawPolyline(spriteBatch, camera, screen, section, closed: false, OverlayStyle.EntranceSectionThicknessPx, OverlayStyle.EntranceColour);
        foreach (var point in _pointEntrances) ScreenLines.Square(spriteBatch, pixel, camera.WorldToScreen(point), OverlayStyle.EntranceMarkerSizePx, OverlayStyle.EntranceColour);
        foreach (var farmyard in _farmyards) ScreenLines.Square(spriteBatch, pixel, camera.WorldToScreen(farmyard.WorldPosition), OverlayStyle.FarmyardMarkerSizePx, OverlayStyle.FarmyardColour);

        foreach (var label in _fieldLabels) DrawLabel(spriteBatch, camera, screen, label, Vector2.Zero);
        var farmyardOffset = new Vector2(0, OverlayStyle.FarmyardMarkerSizePx);
        foreach (var label in _farmyards) DrawLabel(spriteBatch, camera, screen, label, farmyardOffset);

        spriteBatch.End();
    }

    public void Dispose()
    {
        _fills.Dispose();
        _meshRenderer.Dispose();
    }

    private void DrawPolyline(SpriteBatch spriteBatch, Camera2D camera, Rectangle screen, Vector2[] points, bool closed, float thicknessPx, Color colour)
    {
        if (points.Length < 2) return;
        var previous = camera.WorldToScreen(closed ? points[^1] : points[0]);
        for (var i = closed ? 0 : 1; i < points.Length; i++)
        {
            var current = camera.WorldToScreen(points[i]);
            ScreenLines.Line(spriteBatch, _ui.Pixel, screen, previous, current, thicknessPx, colour);
            previous = current;
        }
    }

    /// <summary>Draws a label centred below <paramref name="offsetPx"/> from its point, once its area is wide enough on screen to hold it.</summary>
    private void DrawLabel(SpriteBatch spriteBatch, Camera2D camera, Rectangle screen, Label label, Vector2 offsetPx)
    {
        if (label.MinWorldWidthPx > 0 && label.MinWorldWidthPx * camera.Zoom < label.SizePx.X) return;
        var centre = camera.WorldToScreen(label.WorldPosition) + offsetPx;
        var topLeft = new Vector2(MathF.Round(centre.X - label.SizePx.X / 2), MathF.Round(centre.Y - label.SizePx.Y / 2));
        if (topLeft.X > screen.Right || topLeft.Y > screen.Bottom || topLeft.X + label.SizePx.X < 0 || topLeft.Y + label.SizePx.Y < 0) return;
        spriteBatch.DrawString(_ui.Font, label.Text, topLeft + Vector2.One, OverlayStyle.LabelShadowColour);
        spriteBatch.DrawString(_ui.Font, label.Text, topLeft, OverlayStyle.LabelColour);
    }

    /// <param name="minWorldWidthPx">The label shows once this many map pixels are wider on screen than the text; 0 always shows it.</param>
    private Label MakeLabel(string text, Vector2 worldPosition, float minWorldWidthPx) =>
        new(text, worldPosition, _ui.Font.MeasureString(text), minWorldWidthPx);

    /// <summary>A point inside the pixels: the middle of the longest run in the middle row.</summary>
    private static Vector2 LabelPoint(PixelSpans pixels)
    {
        for (var offset = 0; offset < pixels.RowCount; offset++)
        {
            // Search outwards from the middle row for one that has runs.
            var y = pixels.Top + pixels.RowCount / 2 + (offset % 2 == 0 ? offset / 2 : -(offset / 2 + 1));
            var row = pixels.Row(y);
            if (row.Length == 0) continue;
            var best = 0;
            for (var i = 2; i < row.Length; i += 2)
                if (row[i + 1] - row[i] > row[best + 1] - row[best]) best = i;
            return new Vector2((row[best] + row[best + 1]) / 2f, y + 0.5f);
        }
        return new Vector2(pixels.Left, pixels.Top);
    }

    private static Vector2 ToVector(PixelPoint p) => new(p.X, p.Y);
}
