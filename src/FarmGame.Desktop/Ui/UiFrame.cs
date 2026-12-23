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

    internal void Begin(InputState input, float deltaSeconds, bool mouseActive)
    {
        Input = input;
        DeltaSeconds = deltaSeconds;
        TimeSeconds += deltaSeconds;
        MouseActive = mouseActive;
    }

    public bool IsMouseOver(Rectangle area) => MouseActive && area.Contains(Input.Mouse.X, Input.Mouse.Y);
}
