using FarmGame.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Ui;

/// <summary>
/// A screen's controls and its open dialogs. While a dialog is open, only the top dialog takes input. A text field
/// that has the keyboard keeps it until it commits, or until the left button goes down anywhere else.
/// Screens check <see cref="CapturedKeyboard"/> and <see cref="MouseOverUi"/> before acting on input themselves.
/// </summary>
public sealed class UiRoot(UiStyle ui)
{
    private readonly List<Control> _controls = [];
    private readonly List<Dialog> _dialogs = [];
    private readonly UiFrame _frame = new();
    private Point _viewportSizePx;

    /// <summary>A dialog or a text field took this frame's keyboard input, so the screen must ignore it (even if it has just let go).</summary>
    public bool CapturedKeyboard { get; private set; }

    /// <summary>Takes the keyboard away from the text field that has it, committing its text.</summary>
    public void ClearFocus() => _frame.Focus(null);

    /// <summary>The cursor is over a control or a dialog is open, so the screen must not act on mouse input.</summary>
    public bool MouseOverUi { get; private set; }

    public void Add(Control control) => _controls.Add(control);

    public void ShowDialog(Dialog dialog)
    {
        dialog.Open(ui, _viewportSizePx);
        _dialogs.Add(dialog);
    }

    public void SetViewport(Point viewportSizePx)
    {
        _viewportSizePx = viewportSizePx;
        foreach (var dialog in _dialogs) dialog.Layout(ui, viewportSizePx);
    }

    public void Update(InputState input, float deltaSeconds, bool mouseActive)
    {
        _frame.Begin(input, deltaSeconds, mouseActive);

        if (_dialogs.Count > 0)
        {
            CapturedKeyboard = true;
            MouseOverUi = true;
            var top = _dialogs[^1];
            _frame.Focus(top.Input);
            top.Update(_frame);
            // Closing may have opened another dialog (an action that reports an error, say).
            _dialogs.RemoveAll(d => d.IsClosed);
            if (_dialogs.Count == 0) _frame.Focus(null);
            return;
        }

        CapturedKeyboard = _frame.Focused is not null;
        MouseOverUi = false;
        if (_frame.Focused is { } focused && (!focused.Visible || (_frame.Input.LeftPressed && !_frame.IsMouseOver(focused.Bounds))))
            _frame.Focus(null);
        // Index loop: a control's event handler may add controls.
        for (var i = 0; i < _controls.Count; i++)
        {
            var control = _controls[i];
            if (!control.Visible) continue;
            control.Update(_frame);
            if (_frame.IsMouseOver(control.Bounds)) MouseOverUi = true;
        }
        if (_frame.Focused is not null) CapturedKeyboard = true;
    }

    /// <summary>Draws the controls and any open dialogs, in its own sprite batch.</summary>
    public void Draw(SpriteBatch spriteBatch)
    {
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        foreach (var control in _controls)
            if (control.Visible) control.Draw(spriteBatch, ui);
        foreach (var dialog in _dialogs) dialog.Draw(spriteBatch, ui, _viewportSizePx);
        spriteBatch.End();
    }
}
