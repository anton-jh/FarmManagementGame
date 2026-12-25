using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Ui;

/// <summary>Shared font, colours and spacing, and the drawing helpers every UI element uses.</summary>
public sealed class UiStyle : IDisposable
{
    /// <summary>Space between a panel's or control's edge and its text.</summary>
    public const int PaddingPx = 8;

    /// <summary>Space between a panel and the edge of the screen.</summary>
    public const int MarginPx = 8;

    /// <summary>Space between neighbouring controls.</summary>
    public const int SpacingPx = 6;

    public const int MinButtonWidthPx = 110;
    public const int BorderPx = 1;

    /// <summary>Shown where text is cut short. The font has no single-character ellipsis.</summary>
    public const string Ellipsis = "...";

    public static readonly Color BackgroundColour = new(24, 26, 28);
    public static readonly Color PanelColour = new(0, 0, 0, 160);
    public static readonly Color SurfaceColour = new(36, 39, 42);
    public static readonly Color ScrimColour = new(0, 0, 0, 150);
    public static readonly Color ControlColour = new(58, 62, 66);
    public static readonly Color ControlHoverColour = new(74, 79, 84);
    public static readonly Color ControlPressedColour = new(48, 51, 54);
    public static readonly Color BorderColour = new(88, 93, 98);
    public static readonly Color AccentColour = new(70, 120, 180);
    public static readonly Color AccentHoverColour = new(86, 138, 200);
    public static readonly Color TextColour = Color.White;
    public static readonly Color MutedTextColour = new(170, 175, 180);
    public static readonly Color DisabledTextColour = new(110, 114, 118);
    public static readonly Color WarningColour = new(232, 172, 64);

    private readonly HashSet<char> _glyphs;

    public SpriteFont Font { get; }

    /// <summary>1×1 white texture for drawing filled rectangles.</summary>
    public Texture2D Pixel { get; }

    /// <summary>Height of one line of text.</summary>
    public int LineHeightPx => Font.LineSpacing;

    /// <summary>Height of a button, list row or text field.</summary>
    public int ControlHeightPx => Font.LineSpacing + PaddingPx * 2;

    public UiStyle(GraphicsDevice device, SpriteFont font)
    {
        Font = font;
        _glyphs = [.. font.Characters];
        Pixel = new Texture2D(device, 1, 1);
        Pixel.SetData([Color.White]);
    }

    /// <summary>The font can draw the character.</summary>
    public bool HasGlyph(char character) => _glyphs.Contains(character);

    public int ButtonWidthPx(string text) => Math.Max(MinButtonWidthPx, (int)MathF.Ceiling(Font.MeasureString(text).X) + PaddingPx * 4);

    /// <summary>Size of a text panel including padding.</summary>
    public Vector2 MeasureTextPanel(StringBuilder text) => Font.MeasureString(text) + new Vector2(PaddingPx * 2);

    public void DrawPanel(SpriteBatch spriteBatch, Rectangle area) => spriteBatch.Draw(Pixel, area, PanelColour);

    public void Fill(SpriteBatch spriteBatch, Rectangle area, Color colour) => spriteBatch.Draw(Pixel, area, colour);

    public void DrawBorder(SpriteBatch spriteBatch, Rectangle area, Color colour)
    {
        spriteBatch.Draw(Pixel, new Rectangle(area.X, area.Y, area.Width, BorderPx), colour);
        spriteBatch.Draw(Pixel, new Rectangle(area.X, area.Bottom - BorderPx, area.Width, BorderPx), colour);
        spriteBatch.Draw(Pixel, new Rectangle(area.X, area.Y, BorderPx, area.Height), colour);
        spriteBatch.Draw(Pixel, new Rectangle(area.Right - BorderPx, area.Y, BorderPx, area.Height), colour);
    }

    public void DrawTextPanel(SpriteBatch spriteBatch, StringBuilder text, Vector2 topLeft)
    {
        var size = MeasureTextPanel(text);
        DrawPanel(spriteBatch, new Rectangle((int)topLeft.X, (int)topLeft.Y, (int)size.X, (int)size.Y));
        spriteBatch.DrawString(Font, text, topLeft + new Vector2(PaddingPx), TextColour);
    }

    /// <summary>Draws one line of text vertically centred in <paramref name="area"/>, starting at its left edge plus padding.</summary>
    public void DrawTextLeft(SpriteBatch spriteBatch, string text, Rectangle area, Color colour)
    {
        var y = area.Y + (area.Height - LineHeightPx) / 2;
        spriteBatch.DrawString(Font, text, new Vector2(area.X + PaddingPx, y), colour);
    }

    public void DrawTextCentred(SpriteBatch spriteBatch, string text, Rectangle area, Color colour)
    {
        var size = Font.MeasureString(text);
        var position = new Vector2(area.X + (area.Width - size.X) / 2f, area.Y + (area.Height - LineHeightPx) / 2f);
        spriteBatch.DrawString(Font, text, new Vector2(MathF.Round(position.X), MathF.Round(position.Y)), colour);
    }

    /// <summary>The text, cut short with <see cref="Ellipsis"/> if it is wider than <paramref name="maxWidthPx"/>. Allocates: call on layout, not per frame.</summary>
    public string FitText(string text, float maxWidthPx)
    {
        if (Font.MeasureString(text).X <= maxWidthPx) return text;
        for (var length = text.Length - 1; length > 0; length--)
        {
            var candidate = string.Concat(text.AsSpan(0, length).TrimEnd(), Ellipsis);
            if (Font.MeasureString(candidate).X <= maxWidthPx) return candidate;
        }
        return Font.MeasureString(Ellipsis).X <= maxWidthPx ? Ellipsis : "";
    }

    /// <summary>
    /// Breaks text into lines no wider than <paramref name="maxWidthPx"/>, at spaces where possible and inside
    /// long words (such as paths) where not. Existing line breaks are kept. Allocates: call on layout, not per frame.
    /// </summary>
    public IReadOnlyList<string> WrapText(string text, float maxWidthPx)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r\n", "\n").Split('\n'))
        {
            var line = new StringBuilder();
            foreach (var word in paragraph.Split(' '))
            {
                var candidate = line.Length == 0 ? word : $"{line} {word}";
                if (Font.MeasureString(candidate).X <= maxWidthPx)
                {
                    line.Clear().Append(candidate);
                    continue;
                }
                if (line.Length > 0)
                {
                    lines.Add(line.ToString());
                    line.Clear();
                }
                // The word alone may still be too wide: break it by characters.
                foreach (var ch in word)
                {
                    if (line.Length > 0 && Font.MeasureString($"{line}{ch}").X > maxWidthPx)
                    {
                        lines.Add(line.ToString());
                        line.Clear();
                    }
                    line.Append(ch);
                }
            }
            lines.Add(line.ToString());
        }
        return lines;
    }

    public void Dispose() => Pixel.Dispose();
}
