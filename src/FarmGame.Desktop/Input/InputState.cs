using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Input;

/// <summary>Keyboard and mouse state for this frame and the previous one.</summary>
public sealed class InputState
{
    public KeyboardState Keyboard { get; private set; }
    public KeyboardState PreviousKeyboard { get; private set; }
    public MouseState Mouse { get; private set; }
    public MouseState PreviousMouse { get; private set; }

    public void Update() => Update(Microsoft.Xna.Framework.Input.Keyboard.GetState(), Microsoft.Xna.Framework.Input.Mouse.GetState());

    /// <summary>Advances one frame with the given device states (used directly by tests).</summary>
    public void Update(KeyboardState keyboard, MouseState mouse)
    {
        PreviousKeyboard = Keyboard;
        PreviousMouse = Mouse;
        Keyboard = keyboard;
        Mouse = mouse;
    }

    public bool IsDown(Keys key) => Keyboard.IsKeyDown(key);
    public bool WasPressed(Keys key) => Keyboard.IsKeyDown(key) && PreviousKeyboard.IsKeyUp(key);

    public Vector2 MousePosition => new(Mouse.X, Mouse.Y);
    public Vector2 MouseDelta => new(Mouse.X - PreviousMouse.X, Mouse.Y - PreviousMouse.Y);

    public bool LeftPressed => Mouse.LeftButton == ButtonState.Pressed && PreviousMouse.LeftButton == ButtonState.Released;
    public bool LeftReleased => Mouse.LeftButton == ButtonState.Released && PreviousMouse.LeftButton == ButtonState.Pressed;

    /// <summary>Wheel movement in notches since last frame (positive = away from the user).</summary>
    public float WheelNotches => (Mouse.ScrollWheelValue - PreviousMouse.ScrollWheelValue) / 120f;
}
