using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Map.Overlays;

/// <summary>Draws lines and markers in screen space with a sprite batch, so they keep their thickness at any zoom.</summary>
public static class ScreenLines
{
    /// <summary>Draws a line from <paramref name="a"/> to <paramref name="b"/>; skipped when it can't touch <paramref name="screen"/>.</summary>
    public static void Line(SpriteBatch spriteBatch, Texture2D pixel, Rectangle screen, Vector2 a, Vector2 b, float thicknessPx, Color colour)
    {
        var pad = thicknessPx;
        if (MathF.Max(a.X, b.X) < screen.Left - pad || MathF.Min(a.X, b.X) > screen.Right + pad ||
            MathF.Max(a.Y, b.Y) < screen.Top - pad || MathF.Min(a.Y, b.Y) > screen.Bottom + pad)
            return;

        var delta = b - a;
        var length = delta.Length();
        if (length < 0.01f) return;
        spriteBatch.Draw(pixel, a, null, colour, MathF.Atan2(delta.Y, delta.X), new Vector2(0, 0.5f),
            new Vector2(length, thicknessPx), SpriteEffects.None, 0);
    }

    /// <summary>A filled square centred on <paramref name="centre"/>.</summary>
    public static void Square(SpriteBatch spriteBatch, Texture2D pixel, Vector2 centre, float sizePx, Color colour)
    {
        var half = sizePx / 2;
        spriteBatch.Draw(pixel, new Vector2(centre.X - half, centre.Y - half), null, colour, 0, Vector2.Zero,
            new Vector2(sizePx), SpriteEffects.None, 0);
    }
}
