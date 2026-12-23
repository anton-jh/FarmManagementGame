using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Ui;

/// <summary>Shared font, colours and spacing, and the text panel every UI element is drawn with.</summary>
public sealed class UiStyle : IDisposable
{
    /// <summary>Space between a panel's edge and its text.</summary>
    public const int PaddingPx = 8;

    /// <summary>Space between a panel and the edge of the screen.</summary>
    public const int MarginPx = 8;

    public static readonly Color PanelColour = new(0, 0, 0, 160);
    public static readonly Color TextColour = Color.White;
    public static readonly Color BackgroundColour = new(24, 26, 28);

    public SpriteFont Font { get; }

    /// <summary>1×1 white texture for drawing filled rectangles.</summary>
    public Texture2D Pixel { get; }

    public UiStyle(GraphicsDevice device, SpriteFont font)
    {
        Font = font;
        Pixel = new Texture2D(device, 1, 1);
        Pixel.SetData([Color.White]);
    }

    /// <summary>Size of a text panel including padding.</summary>
    public Vector2 MeasureTextPanel(StringBuilder text) => Font.MeasureString(text) + new Vector2(PaddingPx * 2);

    public void DrawPanel(SpriteBatch spriteBatch, Rectangle area) => spriteBatch.Draw(Pixel, area, PanelColour);

    public void DrawTextPanel(SpriteBatch spriteBatch, StringBuilder text, Vector2 topLeft)
    {
        var size = MeasureTextPanel(text);
        DrawPanel(spriteBatch, new Rectangle((int)topLeft.X, (int)topLeft.Y, (int)size.X, (int)size.Y));
        spriteBatch.DrawString(Font, text, topLeft + new Vector2(PaddingPx), TextColour);
    }

    public void Dispose() => Pixel.Dispose();
}
