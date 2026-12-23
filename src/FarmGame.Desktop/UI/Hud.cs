using System.Globalization;
using System.Text;
using FarmGame.Core.World;
using FarmGame.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.UI;

/// <summary>Screen-space overlay: map/cursor info, a scale bar and a controls panel.</summary>
public sealed class Hud(SpriteFont font, Texture2D pixel)
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    private static readonly Color Panel = new(0, 0, 0, 160);
    private const int Pad = 8;

    private const string ControlsText =
        "WASD / arrows   pan (Shift = fast)\n" +
        "Right/middle drag   pan\n" +
        "Mouse wheel   zoom at cursor\n" +
        "Q / E   zoom out / in\n" +
        "Home   fit map\n" +
        "F11   fullscreen\n" +
        "F1   hide this help\n" +
        "Esc   quit";

    public bool ShowControls { get; set; } = true;

    public void Draw(SpriteBatch spriteBatch, Camera2D camera, WorldMap world, Vector2? cursorScreen, double fps)
    {
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        var info = new StringBuilder();
        info.Append(Inv, $"{world.Name}   {world.Width}×{world.Height} px   {world.WidthMetres / 1000:F1}×{world.HeightMetres / 1000:F1} km   {world.AreaHectares:N0} ha\n");
        info.Append(Inv, $"Zoom {camera.Zoom:0.###}× ({world.MetresPerPixel / camera.Zoom:0.###} m per screen px)   {fps:0} FPS\n");
        if (cursorScreen is { } cs)
        {
            var w = camera.ScreenToWorld(cs);
            var px = (int)MathF.Floor(w.X);
            var py = (int)MathF.Floor(w.Y);
            info.Append(world.Contains(px, py)
                ? string.Create(Inv, $"Cursor pixel ({px}, {py})   {world.ToMetres(w.X):F1} m E, {world.ToMetres(w.Y):F1} m S")
                : "Cursor off map");
        }
        DrawPanel(spriteBatch, info.ToString().TrimEnd(), new Vector2(Pad, Pad));

        if (ShowControls)
        {
            var size = font.MeasureString(ControlsText);
            DrawPanel(spriteBatch, ControlsText, new Vector2(Pad, camera.ViewportSize.Y - size.Y - Pad * 3));
        }

        DrawScaleBar(spriteBatch, camera, world);
        spriteBatch.End();
    }

    private void DrawPanel(SpriteBatch spriteBatch, string text, Vector2 position)
    {
        var size = font.MeasureString(text);
        spriteBatch.Draw(pixel, new Rectangle((int)position.X, (int)position.Y, (int)size.X + Pad * 2, (int)size.Y + Pad * 2), Panel);
        spriteBatch.DrawString(font, text, position + new Vector2(Pad), Color.White);
    }

    /// <summary>A bar of a round ground distance (1, 2 or 5 × 10ⁿ m) about 100–250 screen pixels long.</summary>
    private void DrawScaleBar(SpriteBatch spriteBatch, Camera2D camera, WorldMap world)
    {
        var metresPerScreenPx = world.MetresPerPixel / camera.Zoom;
        var metres = NiceDistance(metresPerScreenPx * 120);
        var length = (int)MathF.Round((float)(metres / metresPerScreenPx));
        var label = metres >= 1000 ? $"{metres / 1000:0.##} km" : $"{metres:0.##} m";
        var labelSize = font.MeasureString(label);

        var right = camera.ViewportSize.X - Pad * 2;
        var baseline = camera.ViewportSize.Y - Pad * 2;
        var left = right - length;

        spriteBatch.Draw(pixel, new Rectangle(left - Pad, baseline - (int)labelSize.Y - 14, length + Pad * 2, (int)labelSize.Y + 20), Panel);
        spriteBatch.Draw(pixel, new Rectangle(left, baseline - 4, length, 3), Color.White);
        spriteBatch.Draw(pixel, new Rectangle(left, baseline - 10, 2, 9), Color.White);
        spriteBatch.Draw(pixel, new Rectangle(right - 2, baseline - 10, 2, 9), Color.White);
        spriteBatch.DrawString(font, label, new Vector2(left + (length - labelSize.X) / 2, baseline - labelSize.Y - 10), Color.White);
    }

    public static double NiceDistance(double approx)
    {
        if (approx <= 0) return 1;
        var magnitude = Math.Pow(10, Math.Floor(Math.Log10(approx)));
        var normalised = approx / magnitude;
        var nice = normalised < 1.5 ? 1 : normalised < 3.5 ? 2 : normalised < 7.5 ? 5 : 10;
        return nice * magnitude;
    }
}
