using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Ui;

/// <param name="WidthFraction">Share of the list's width; the shares of all columns should add up to 1.</param>
public sealed record ListColumn(string Header, float WidthFraction);

/// <param name="Warning">Drawn in the warning colour, like a badge.</param>
public readonly record struct ListCell(string Text, bool Warning = false);

public sealed record ListRow(IReadOnlyList<ListCell> Cells);

/// <summary>
/// A scrolling table with a header row and single selection. Click selects, double-click or
/// <see cref="Activate"/> activates; the screen maps keys to <see cref="MoveSelection"/> and <see cref="Activate"/>.
/// </summary>
public sealed class ListView(UiStyle ui, IReadOnlyList<ListColumn> columns) : Control
{
    private const double DoubleClickSeconds = 0.4;

    private IReadOnlyList<ListRow> _rows = [];
    private string[][] _shownCells = [];
    private string[] _shownHeaders = [];
    private int _firstVisibleRow;
    private int _hoveredRow = -1;
    private int _lastClickedRow = -1;
    private double _lastClickSeconds = double.NegativeInfinity;

    public int SelectedIndex { get; private set; } = -1;

    /// <summary>Shown in the empty list.</summary>
    public string EmptyText { get; set; } = "";

    public event Action? SelectionChanged;

    /// <summary>A row was double-clicked or <see cref="Activate"/> was called with a row selected.</summary>
    public event Action<int>? Activated;

    /// <summary>Replaces the rows. The selection keeps its index, clamped to the new rows; it is cleared if there are none.</summary>
    public void SetRows(IReadOnlyList<ListRow> rows)
    {
        _rows = rows;
        Fit();
        var selected = rows.Count == 0 ? -1 : Math.Clamp(SelectedIndex < 0 ? 0 : SelectedIndex, 0, rows.Count - 1);
        Select(selected);
    }

    public void Select(int index)
    {
        if (index < -1 || index >= _rows.Count) throw new ArgumentOutOfRangeException(nameof(index));
        var changed = index != SelectedIndex;
        SelectedIndex = index;
        ScrollIntoView(index);
        if (changed) SelectionChanged?.Invoke();
    }

    public void MoveSelection(int delta)
    {
        if (_rows.Count == 0) return;
        Select(Math.Clamp(SelectedIndex + delta, 0, _rows.Count - 1));
    }

    public void Activate()
    {
        if (Enabled && SelectedIndex >= 0) Activated?.Invoke(SelectedIndex);
    }

    private int RowHeightPx => ui.ControlHeightPx;

    private Rectangle RowsArea => new(Bounds.X, Bounds.Y + RowHeightPx, Bounds.Width, Math.Max(0, Bounds.Height - RowHeightPx));

    private int VisibleRowCount => Math.Max(1, RowsArea.Height / RowHeightPx);

    public override void Update(UiFrame frame)
    {
        _hoveredRow = -1;
        if (!Enabled || !frame.IsMouseOver(RowsArea)) return;

        var input = frame.Input;
        if (input.WheelNotches != 0)
        {
            _firstVisibleRow -= (int)MathF.Round(input.WheelNotches * 3);
            ClampScroll();
        }

        var row = _firstVisibleRow + (input.Mouse.Y - RowsArea.Y) / RowHeightPx;
        if (row >= _rows.Count) return;
        _hoveredRow = row;

        if (!input.LeftPressed) return;
        var doubleClick = row == _lastClickedRow && frame.TimeSeconds - _lastClickSeconds <= DoubleClickSeconds;
        Select(row);
        _lastClickedRow = row;
        _lastClickSeconds = doubleClick ? double.NegativeInfinity : frame.TimeSeconds;
        if (doubleClick) Activated?.Invoke(row);
    }

    public override void Draw(SpriteBatch spriteBatch, UiStyle style)
    {
        style.Fill(spriteBatch, Bounds, UiStyle.SurfaceColour);

        var header = new Rectangle(Bounds.X, Bounds.Y, Bounds.Width, RowHeightPx);
        style.Fill(spriteBatch, header, UiStyle.ControlPressedColour);
        for (var c = 0; c < columns.Count; c++)
            style.DrawTextLeft(spriteBatch, _shownHeaders[c], CellBounds(header, c), UiStyle.MutedTextColour);

        if (_rows.Count == 0)
        {
            style.DrawTextLeft(spriteBatch, EmptyText, new Rectangle(RowsArea.X, RowsArea.Y, RowsArea.Width, RowHeightPx), UiStyle.MutedTextColour);
        }

        var last = Math.Min(_rows.Count, _firstVisibleRow + VisibleRowCount);
        for (var r = _firstVisibleRow; r < last; r++)
        {
            var rowBounds = new Rectangle(RowsArea.X, RowsArea.Y + (r - _firstVisibleRow) * RowHeightPx, RowsArea.Width, RowHeightPx);
            if (r == SelectedIndex) style.Fill(spriteBatch, rowBounds, UiStyle.AccentColour);
            else if (r == _hoveredRow) style.Fill(spriteBatch, rowBounds, UiStyle.ControlColour);

            var cells = _rows[r].Cells;
            for (var c = 0; c < columns.Count && c < cells.Count; c++)
            {
                var colour = !Enabled ? UiStyle.DisabledTextColour : cells[c].Warning ? UiStyle.WarningColour : UiStyle.TextColour;
                style.DrawTextLeft(spriteBatch, _shownCells[r][c], CellBounds(rowBounds, c), colour);
            }
        }

        style.DrawBorder(spriteBatch, Bounds, UiStyle.BorderColour);
    }

    protected override void OnBoundsChanged()
    {
        Fit();
        ClampScroll();
    }

    private Rectangle CellBounds(Rectangle row, int column)
    {
        var x = row.X;
        for (var c = 0; c < column; c++) x += (int)(row.Width * columns[c].WidthFraction);
        var width = column == columns.Count - 1 ? row.Right - x : (int)(row.Width * columns[column].WidthFraction);
        return new Rectangle(x, row.Y, width, row.Height);
    }

    /// <summary>Cuts cell text to the column widths once, so drawing allocates nothing.</summary>
    private void Fit()
    {
        var row = new Rectangle(Bounds.X, 0, Bounds.Width, RowHeightPx);
        _shownHeaders = new string[columns.Count];
        for (var c = 0; c < columns.Count; c++)
            _shownHeaders[c] = ui.FitText(columns[c].Header, CellBounds(row, c).Width - UiStyle.PaddingPx * 2);

        _shownCells = new string[_rows.Count][];
        for (var r = 0; r < _rows.Count; r++)
        {
            var cells = _rows[r].Cells;
            _shownCells[r] = new string[columns.Count];
            for (var c = 0; c < columns.Count; c++)
                _shownCells[r][c] = c < cells.Count ? ui.FitText(cells[c].Text, CellBounds(row, c).Width - UiStyle.PaddingPx * 2) : "";
        }
    }

    private void ScrollIntoView(int index)
    {
        if (index < 0) return;
        if (index < _firstVisibleRow) _firstVisibleRow = index;
        else if (index >= _firstVisibleRow + VisibleRowCount) _firstVisibleRow = index - VisibleRowCount + 1;
        ClampScroll();
    }

    private void ClampScroll() => _firstVisibleRow = Math.Clamp(_firstVisibleRow, 0, Math.Max(0, _rows.Count - VisibleRowCount));
}
