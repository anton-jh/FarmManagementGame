using System.Text;
using FarmGame.Core.Maps;
using FarmGame.Core.World;
using FarmGame.Desktop.Camera;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Hud;

/// <summary>Screen-space overlay: map and cursor info, a scale bar and the controls help.</summary>
public sealed class HudOverlay(UiStyle ui)
{
    private const float ScaleBarTargetLengthPx = 120f;
    private const int ScaleBarThicknessPx = 3;
    private const int ScaleBarTickHeightPx = 9;

    private readonly StringBuilder _info = new(256);
    private readonly StringBuilder _scaleLabel = new(16);
    private readonly StringBuilder _controls = new(
        "WASD / arrows   pan (Shift = fast)\n" +
        "Right/middle drag   pan\n" +
        "Mouse wheel   zoom at cursor\n" +
        "Q / E   zoom out / in\n" +
        "Home   fit map\n" +
        "Tab   show / hide map content\n" +
        "F11   fullscreen\n" +
        "F1   hide this help\n" +
        "Esc   main menu");

    public bool ShowControls { get; set; } = true;

    public void Draw(SpriteBatch spriteBatch, Camera2D camera, WorldMap world, FieldLayer fields, Vector2? cursorScreen, double framesPerSecond)
    {
        HudText.WriteInfo(_info, camera, world, fields, cursorScreen, framesPerSecond);

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);

        ui.DrawTextPanel(spriteBatch, _info, new Vector2(UiStyle.MarginPx));

        if (ShowControls)
        {
            var size = ui.MeasureTextPanel(_controls);
            ui.DrawTextPanel(spriteBatch, _controls, new Vector2(UiStyle.MarginPx, camera.ViewportSizePx.Y - size.Y - UiStyle.MarginPx));
        }

        DrawScaleBar(spriteBatch, camera, world);
        spriteBatch.End();
    }

    private void DrawScaleBar(SpriteBatch spriteBatch, Camera2D camera, WorldMap world)
    {
        var metresPerScreenPx = world.MetresPerPixel / camera.Zoom;
        var metres = HudText.NiceDistance(metresPerScreenPx * ScaleBarTargetLengthPx);
        var lengthPx = (int)MathF.Round((float)(metres / metresPerScreenPx));
        HudText.WriteDistance(_scaleLabel, metres);
        var labelSize = ui.Font.MeasureString(_scaleLabel);

        var panelWidth = Math.Max(lengthPx, (int)labelSize.X) + UiStyle.PaddingPx * 2;
        var panelHeight = (int)labelSize.Y + ScaleBarTickHeightPx + UiStyle.PaddingPx * 2;
        var panel = new Rectangle(
            camera.ViewportSizePx.X - UiStyle.MarginPx - panelWidth,
            camera.ViewportSizePx.Y - UiStyle.MarginPx - panelHeight,
            panelWidth, panelHeight);
        ui.DrawPanel(spriteBatch, panel);

        var barLeft = panel.Center.X - lengthPx / 2;
        var barBottom = panel.Bottom - UiStyle.PaddingPx;
        spriteBatch.Draw(ui.Pixel, new Rectangle(barLeft, barBottom - ScaleBarThicknessPx, lengthPx, ScaleBarThicknessPx), UiStyle.TextColour);
        spriteBatch.Draw(ui.Pixel, new Rectangle(barLeft, barBottom - ScaleBarTickHeightPx, 2, ScaleBarTickHeightPx), UiStyle.TextColour);
        spriteBatch.Draw(ui.Pixel, new Rectangle(barLeft + lengthPx - 2, barBottom - ScaleBarTickHeightPx, 2, ScaleBarTickHeightPx), UiStyle.TextColour);
        spriteBatch.DrawString(ui.Font, _scaleLabel, new Vector2(panel.Center.X - labelSize.X / 2, panel.Top + UiStyle.PaddingPx), UiStyle.TextColour);
    }
}
