using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Ui;

/// <summary>One line of text, cut short to fit its bounds.</summary>
public sealed class Label(UiStyle ui, string text) : Control
{
    private string _text = text;
    private string _shown = text;

    public string Text
    {
        get => _text;
        set
        {
            if (_text == value) return;
            _text = value;
            Fit();
        }
    }

    public Color Colour { get; set; } = UiStyle.TextColour;

    public override void Draw(SpriteBatch spriteBatch, UiStyle style) => style.DrawTextLeft(spriteBatch, _shown, Bounds, Colour);

    protected override void OnBoundsChanged() => Fit();

    private void Fit() => _shown = ui.FitText(_text, Bounds.Width - UiStyle.PaddingPx * 2);
}
