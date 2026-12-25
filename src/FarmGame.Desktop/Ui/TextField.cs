using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Ui;

/// <summary>
/// One line of editable text. Clicking it gives it the keyboard; Enter or clicking elsewhere commits the text,
/// Esc puts back the text it had. Left, Right, Home, End, Backspace and Delete move and delete.
/// </summary>
public sealed class TextField(UiStyle ui) : Control
{
    private const double CaretBlinkSeconds = 0.5;
    private const double RepeatDelaySeconds = 0.45;
    private const double RepeatIntervalSeconds = 0.04;
    private static readonly Keys[] RepeatingKeys = [Keys.Back, Keys.Delete, Keys.Left, Keys.Right];

    private string _text = "";
    private string _textBeforeEditing = "";
    private int _caret;
    private int _firstShown;
    private string _shown = "";
    private float _caretXPx;
    private Keys _heldKey;
    private double _nextRepeatSeconds;
    private double _focusedSinceSeconds;
    private double _timeSeconds;
    private bool _hovered;

    public int MaxLength { get; init; } = 60;

    public string Text
    {
        get => _text;
        set
        {
            var text = value.Length > MaxLength ? value[..MaxLength] : value;
            if (_text == text) return;
            _text = text;
            _caret = Math.Min(_caret, _text.Length);
            Fit();
        }
    }

    public bool IsFocused { get; private set; }

    /// <summary>The text was committed with Enter or by moving away, and differs from what it was before editing.</summary>
    public event Action<string>? Committed;

    public override void Update(UiFrame frame)
    {
        _timeSeconds = frame.TimeSeconds;
        _hovered = Enabled && frame.IsMouseOver(Bounds);
        if (!Enabled) return;
        if (frame.Input.LeftPressed && _hovered && !IsFocused) frame.Focus(this);
        if (!IsFocused) return;

        var input = frame.Input;
        foreach (var character in input.TypedCharacters)
            if (_text.Length < MaxLength && ui.HasGlyph(character))
            {
                _text = _text.Insert(_caret, character.ToString());
                _caret++;
                Fit();
            }

        foreach (var key in RepeatingKeys)
            if (Repeats(frame, key)) Edit(key);
        if (input.WasPressed(Keys.Home)) MoveCaret(0);
        if (input.WasPressed(Keys.End)) MoveCaret(_text.Length);
        if (input.WasPressed(Keys.Enter)) frame.Focus(null);
        else if (input.WasPressed(Keys.Escape))
        {
            Text = _textBeforeEditing;
            frame.Focus(null);
        }
    }

    public override void Draw(SpriteBatch spriteBatch, UiStyle style)
    {
        style.Fill(spriteBatch, Bounds, IsFocused ? UiStyle.SurfaceColour : _hovered ? UiStyle.ControlHoverColour : UiStyle.ControlColour);
        style.DrawBorder(spriteBatch, Bounds, IsFocused ? UiStyle.AccentColour : UiStyle.BorderColour);
        style.DrawTextLeft(spriteBatch, _shown, Bounds, Enabled ? UiStyle.TextColour : UiStyle.DisabledTextColour);
        if (IsFocused && ((int)((_timeSeconds - _focusedSinceSeconds) / CaretBlinkSeconds) & 1) == 0)
        {
            var x = Bounds.X + UiStyle.PaddingPx + (int)_caretXPx;
            style.Fill(spriteBatch, new Rectangle(x, Bounds.Y + UiStyle.PaddingPx / 2, UiStyle.BorderPx * 2, Bounds.Height - UiStyle.PaddingPx), UiStyle.TextColour);
        }
    }

    /// <summary>Called by <see cref="UiRoot"/> when the keyboard moves to or away from this field.</summary>
    internal void SetFocused(bool focused, double timeSeconds)
    {
        if (focused == IsFocused) return;
        IsFocused = focused;
        _heldKey = Keys.None;
        if (focused)
        {
            _textBeforeEditing = _text;
            _focusedSinceSeconds = timeSeconds;
            _caret = _text.Length;
            Fit();
            return;
        }
        _firstShown = 0;
        Fit();
        if (_text != _textBeforeEditing) Committed?.Invoke(_text);
    }

    protected override void OnBoundsChanged() => Fit();

    /// <summary>True on the frame the key goes down, then repeatedly while it is held.</summary>
    private bool Repeats(UiFrame frame, Keys key)
    {
        if (frame.Input.WasPressed(key))
        {
            _heldKey = key;
            _nextRepeatSeconds = frame.TimeSeconds + RepeatDelaySeconds;
            _focusedSinceSeconds = frame.TimeSeconds;
            return true;
        }
        if (_heldKey != key || !frame.Input.IsDown(key)) return false;
        if (frame.TimeSeconds < _nextRepeatSeconds) return false;
        _nextRepeatSeconds = frame.TimeSeconds + RepeatIntervalSeconds;
        return true;
    }

    private void Edit(Keys key)
    {
        switch (key)
        {
            case Keys.Back when _caret > 0:
                _text = _text.Remove(_caret - 1, 1);
                _caret--;
                break;
            case Keys.Delete when _caret < _text.Length:
                _text = _text.Remove(_caret, 1);
                break;
            case Keys.Left:
                _caret = Math.Max(0, _caret - 1);
                break;
            case Keys.Right:
                _caret = Math.Min(_text.Length, _caret + 1);
                break;
        }
        Fit();
    }

    private void MoveCaret(int position)
    {
        _caret = position;
        Fit();
    }

    /// <summary>Picks the stretch of text to show so the caret stays in view. Allocates: runs on edits, not per frame.</summary>
    private void Fit()
    {
        var widthPx = Math.Max(1, Bounds.Width - UiStyle.PaddingPx * 2);
        if (!IsFocused)
        {
            _shown = ui.FitText(_text, widthPx);
            return;
        }
        _firstShown = Math.Min(_firstShown, _caret);
        while (_firstShown < _caret && ui.Font.MeasureString(_text[_firstShown.._caret]).X > widthPx) _firstShown++;
        var end = _firstShown;
        while (end < _text.Length && ui.Font.MeasureString(_text[_firstShown..(end + 1)]).X <= widthPx) end++;
        _shown = _text[_firstShown..end];
        _caretXPx = ui.Font.MeasureString(_text[_firstShown.._caret]).X;
    }
}
