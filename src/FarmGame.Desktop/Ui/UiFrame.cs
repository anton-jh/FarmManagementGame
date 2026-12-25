using FarmGame.Desktop.Input;
using Microsoft.Xna.Framework;

namespace FarmGame.Desktop.Ui;

/// <summary>What a control sees of the current frame. One instance is reused every frame.</summary>
public sealed class UiFrame
{
    public InputState Input { get; private set; } = null!;
    public float DeltaSeconds { get; private set; }

    /// <summary>Seconds since the UI started; for double-clicks and animation only.</summary>
    public double TimeSeconds { get; private set; }

    public bool MouseActive { get; private set; }

    /// <summary>The text field that has the keyboard, if any.</summary>
    public TextField? Focused { get; private set; }

    internal void Begin(InputState input, float deltaSeconds, bool mouseActive)
    {
        Input = input;
        DeltaSeconds = deltaSeconds;
        TimeSeconds += deltaSeconds;
        MouseActive = mouseActive;
    }

    /// <summary>Gives the keyboard to <paramref name="field"/>, or takes it away with null. The field losing it commits its text.</summary>
    public void Focus(TextField? field)
    {
        if (Focused == field) return;
        var previous = Focused;
        Focused = field;
        previous?.SetFocused(false, TimeSeconds);
        field?.SetFocused(true, TimeSeconds);
    }

    public bool IsMouseOver(Rectangle area) => MouseActive && area.Contains(Input.Mouse.X, Input.Mouse.Y);
}
