using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Ui;

/// <summary>Label and value pairs, one per line: the label muted on the left, the value in a second column.</summary>
public sealed class PropertyList(UiStyle ui) : Control
{
    private const float LabelColumnFraction = 0.42f;

    private IReadOnlyList<(string Label, string Value)> _rows = [];
    private (string Label, string Value)[] _shown = [];

    public int RowCount => _rows.Count;

    /// <summary>Height that shows <paramref name="rowCount"/> rows.</summary>
    public int HeightFor(int rowCount) => rowCount * ui.LineHeightPx + (rowCount > 0 ? UiStyle.PaddingPx : 0);

    public void SetRows(IReadOnlyList<(string Label, string Value)> rows)
    {
        _rows = rows;
        Fit();
    }

    public override void Draw(SpriteBatch spriteBatch, UiStyle style)
    {
        var labelWidth = (int)(Bounds.Width * LabelColumnFraction);
        for (var i = 0; i < _shown.Length; i++)
        {
            var y = Bounds.Y + i * style.LineHeightPx;
            style.DrawTextLeft(spriteBatch, _shown[i].Label, new Rectangle(Bounds.X, y, labelWidth, style.LineHeightPx), UiStyle.MutedTextColour);
            style.DrawTextLeft(spriteBatch, _shown[i].Value, new Rectangle(Bounds.X + labelWidth, y, Bounds.Width - labelWidth, style.LineHeightPx), UiStyle.TextColour);
        }
    }

    protected override void OnBoundsChanged() => Fit();

    /// <summary>Cuts the text to the columns once, so drawing allocates nothing.</summary>
    private void Fit()
    {
        var labelWidth = (int)(Bounds.Width * LabelColumnFraction) - UiStyle.PaddingPx * 2;
        var valueWidth = Bounds.Width - (int)(Bounds.Width * LabelColumnFraction) - UiStyle.PaddingPx * 2;
        _shown = _rows.Select(r => (ui.FitText(r.Label, labelWidth), ui.FitText(r.Value, valueWidth))).ToArray();
    }
}
