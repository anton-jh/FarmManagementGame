using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Ui;

/// <summary>Shows how far a long operation has got. With no <see cref="Fraction"/>, a block sweeps across to show it is still working.</summary>
public sealed class ProgressBar : Control
{
    private const double SweepSeconds = 1.4;
    private const float SweepWidthFraction = 0.25f;

    private double _timeSeconds;

    /// <summary>0 to 1, or null when the amount of work left isn't known.</summary>
    public float? Fraction { get; set; }

    public override void Update(UiFrame frame) => _timeSeconds = frame.TimeSeconds;

    public override void Draw(SpriteBatch spriteBatch, UiStyle ui)
    {
        ui.Fill(spriteBatch, Bounds, UiStyle.ControlPressedColour);
        var inner = Bounds;
        inner.Inflate(-2, -2);

        if (Fraction is { } fraction)
        {
            var width = (int)(inner.Width * Math.Clamp(fraction, 0f, 1f));
            ui.Fill(spriteBatch, new Rectangle(inner.X, inner.Y, width, inner.Height), UiStyle.AccentColour);
        }
        else
        {
            var blockWidth = (int)(inner.Width * SweepWidthFraction);
            var phase = (float)(_timeSeconds % SweepSeconds / SweepSeconds);
            var x = inner.X - blockWidth + (int)((inner.Width + blockWidth) * phase);
            var left = Math.Max(x, inner.X);
            var right = Math.Min(x + blockWidth, inner.Right);
            if (right > left) ui.Fill(spriteBatch, new Rectangle(left, inner.Y, right - left, inner.Height), UiStyle.AccentColour);
        }

        ui.DrawBorder(spriteBatch, Bounds, UiStyle.BorderColour);
    }
}
