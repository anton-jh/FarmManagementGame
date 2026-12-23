using System.Text;
using FarmGame.Desktop.Input;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Errors;

/// <summary>Shows a failure that stops the game from starting, in plain words, centred on screen.</summary>
public sealed class ErrorScreen : IScreen
{
    private readonly UiStyle _ui;
    private readonly StringBuilder _text;
    private Point _viewportSizePx;

    public ErrorScreen(UiStyle ui, Point viewportSizePx, string title, string details)
    {
        _ui = ui;
        _viewportSizePx = viewportSizePx;
        _text = new StringBuilder()
            .AppendLine(title)
            .AppendLine()
            .AppendLine(details)
            .AppendLine()
            .Append("Full details: ").AppendLine(ErrorLog.FilePath)
            .Append("Press Esc to quit.");
    }

    public void SetViewport(Point viewportSizePx) => _viewportSizePx = viewportSizePx;

    public void Update(InputState input, float deltaSeconds, bool mouseActive)
    {
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        var size = _ui.MeasureTextPanel(_text);
        var topLeft = new Vector2(
            MathF.Max(UiStyle.MarginPx, (_viewportSizePx.X - size.X) / 2f),
            MathF.Max(UiStyle.MarginPx, (_viewportSizePx.Y - size.Y) / 2f));

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        _ui.DrawTextPanel(spriteBatch, _text, topLeft);
        spriteBatch.End();
    }

    public void Dispose()
    {
    }
}
