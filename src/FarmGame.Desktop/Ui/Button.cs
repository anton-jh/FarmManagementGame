using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Ui;

/// <summary>A push button. Clicks when the left button is released over it after being pressed over it.</summary>
public sealed class Button(string text) : Control
{
    private bool _hovered;
    private bool _pressed;

    public string Text { get; set; } = text;

    /// <summary>Drawn in the accent colour: the action Enter would take, or the screen's main action.</summary>
    public bool Primary { get; init; }

    /// <summary>Drawn as pressed in, with an accent edge: the chosen one of a set, such as the active tool.</summary>
    public bool Checked { get; set; }

    public event Action? Clicked;

    public override void Update(UiFrame frame)
    {
        _hovered = Enabled && frame.IsMouseOver(Bounds);
        var input = frame.Input;
        if (!Enabled)
        {
            _pressed = false;
            return;
        }

        if (input.LeftPressed && _hovered) _pressed = true;
        if (!input.LeftReleased) return;

        var click = _pressed && _hovered;
        _pressed = false;
        if (click) Clicked?.Invoke();
    }

    /// <summary>Acts as if clicked, if enabled (used for keyboard shortcuts).</summary>
    public void Click()
    {
        if (Enabled) Clicked?.Invoke();
    }

    public override void Draw(SpriteBatch spriteBatch, UiStyle ui)
    {
        var fill = !Enabled ? UiStyle.ControlPressedColour
            : (_pressed && _hovered) || Checked ? UiStyle.ControlPressedColour
            : Primary ? (_hovered ? UiStyle.AccentHoverColour : UiStyle.AccentColour)
            : _hovered ? UiStyle.ControlHoverColour : UiStyle.ControlColour;
        ui.Fill(spriteBatch, Bounds, fill);
        ui.DrawBorder(spriteBatch, Bounds, Checked ? UiStyle.AccentHoverColour : UiStyle.BorderColour);
        ui.DrawTextCentred(spriteBatch, Text, Bounds, Enabled ? UiStyle.TextColour : UiStyle.DisabledTextColour);
    }
}
