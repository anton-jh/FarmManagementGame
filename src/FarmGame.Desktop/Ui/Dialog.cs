using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Ui;

public enum DialogButtonRole
{
    None,

    /// <summary>Chosen by Enter. Drawn as the primary button.</summary>
    Default,

    /// <summary>Chosen by Esc.</summary>
    Cancel,
}

public sealed record DialogButton(string Text, Action? OnChosen = null, DialogButtonRole Role = DialogButtonRole.None);

/// <summary>
/// A modal message with buttons, shown through <see cref="UiRoot.ShowDialog"/>. Any button closes it, then runs its action.
/// Esc chooses the cancel button; a dialog without one closes on Esc without running anything.
/// </summary>
public sealed class Dialog
{
    private const int MaxWidthPx = 560;

    private readonly string _title;
    private readonly string _message;
    private readonly IReadOnlyList<DialogButton> _buttonSpecs;
    private readonly List<Button> _buttons = [];
    private IReadOnlyList<string> _messageLines = [];
    private Rectangle _bounds;

    public Dialog(string title, string message, params IReadOnlyList<DialogButton> buttons)
    {
        if (buttons.Count == 0) throw new ArgumentException("A dialog needs at least one button.", nameof(buttons));
        if (buttons.Count(b => b.Role == DialogButtonRole.Default) > 1) throw new ArgumentException("At most one default button.", nameof(buttons));
        if (buttons.Count(b => b.Role == DialogButtonRole.Cancel) > 1) throw new ArgumentException("At most one cancel button.", nameof(buttons));
        _title = title;
        _message = message;
        _buttonSpecs = buttons;
    }

    /// <summary>A message with a single OK button. Enter and Esc both close it.</summary>
    public static Dialog Message(string title, string message) => new(title, message, new DialogButton("OK", null, DialogButtonRole.Default));

    internal bool IsClosed { get; private set; }

    internal void Open(UiStyle ui, Point viewportSizePx)
    {
        _buttons.Clear();
        foreach (var spec in _buttonSpecs)
        {
            var button = new Button(spec.Text) { Primary = spec.Role == DialogButtonRole.Default };
            button.Clicked += () => Choose(spec);
            _buttons.Add(button);
        }
        Layout(ui, viewportSizePx);
    }

    internal void Layout(UiStyle ui, Point viewportSizePx)
    {
        var width = Math.Min(MaxWidthPx, viewportSizePx.X - UiStyle.MarginPx * 2);
        var textWidth = width - UiStyle.PaddingPx * 2;
        _messageLines = ui.WrapText(_message, textWidth);

        var buttonRowWidth = _buttons.Sum(b => ui.ButtonWidthPx(b.Text)) + UiStyle.SpacingPx * (_buttons.Count - 1);
        width = Math.Max(width, buttonRowWidth + UiStyle.PaddingPx * 2);

        var height = UiStyle.PaddingPx + ui.LineHeightPx + UiStyle.SpacingPx
                     + _messageLines.Count * ui.LineHeightPx
                     + UiStyle.PaddingPx * 2 + ui.ControlHeightPx + UiStyle.PaddingPx;
        _bounds = new Rectangle((viewportSizePx.X - width) / 2, (viewportSizePx.Y - height) / 2, width, height);

        var x = _bounds.Right - UiStyle.PaddingPx;
        var y = _bounds.Bottom - UiStyle.PaddingPx - ui.ControlHeightPx;
        for (var i = _buttons.Count - 1; i >= 0; i--)
        {
            var w = ui.ButtonWidthPx(_buttons[i].Text);
            x -= w;
            _buttons[i].Bounds = new Rectangle(x, y, w, ui.ControlHeightPx);
            x -= UiStyle.SpacingPx;
        }
    }

    internal void Update(UiFrame frame)
    {
        var input = frame.Input;
        if (input.WasPressed(Microsoft.Xna.Framework.Input.Keys.Enter))
        {
            var spec = _buttonSpecs.FirstOrDefault(b => b.Role == DialogButtonRole.Default);
            if (spec is not null) Choose(spec);
        }
        else if (input.WasPressed(Microsoft.Xna.Framework.Input.Keys.Escape))
        {
            var spec = _buttonSpecs.FirstOrDefault(b => b.Role == DialogButtonRole.Cancel);
            if (spec is not null) Choose(spec);
            else IsClosed = true;
        }
        if (IsClosed) return;

        foreach (var button in _buttons)
        {
            button.Update(frame);
            if (IsClosed) return;
        }
    }

    internal void Draw(SpriteBatch spriteBatch, UiStyle ui, Point viewportSizePx)
    {
        ui.Fill(spriteBatch, new Rectangle(0, 0, viewportSizePx.X, viewportSizePx.Y), UiStyle.ScrimColour);
        ui.Fill(spriteBatch, _bounds, UiStyle.SurfaceColour);
        ui.DrawBorder(spriteBatch, _bounds, UiStyle.BorderColour);

        var x = _bounds.X + UiStyle.PaddingPx;
        var y = _bounds.Y + UiStyle.PaddingPx;
        spriteBatch.DrawString(ui.Font, _title, new Vector2(x, y), UiStyle.TextColour);
        y += ui.LineHeightPx + UiStyle.SpacingPx;
        foreach (var line in _messageLines)
        {
            spriteBatch.DrawString(ui.Font, line, new Vector2(x, y), UiStyle.MutedTextColour);
            y += ui.LineHeightPx;
        }

        foreach (var button in _buttons) button.Draw(spriteBatch, ui);
    }

    private void Choose(DialogButton spec)
    {
        if (IsClosed) return;
        IsClosed = true;
        spec.OnChosen?.Invoke();
    }
}
