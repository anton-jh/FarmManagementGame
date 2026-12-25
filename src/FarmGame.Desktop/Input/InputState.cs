using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Input;

/// <summary>Keyboard and mouse state for this frame and the previous one, plus the text typed since the last frame.</summary>
public sealed class InputState
{
    private readonly List<char> _pendingCharacters = [];
    private readonly List<char> _typedCharacters = [];

    public KeyboardState Keyboard { get; private set; }
    public KeyboardState PreviousKeyboard { get; private set; }
    public MouseState Mouse { get; private set; }
    public MouseState PreviousMouse { get; private set; }

    /// <summary>Printable characters typed since the last frame, in order. Editing keys such as Backspace come as key presses.</summary>
    public IReadOnlyList<char> TypedCharacters => _typedCharacters;

    /// <summary>Queues a character from the window's text input; it shows up in <see cref="TypedCharacters"/> next frame.</summary>
    public void AddTypedCharacter(char character)
    {
        if (!char.IsControl(character)) _pendingCharacters.Add(character);
    }

    public void Update() => Update(Microsoft.Xna.Framework.Input.Keyboard.GetState(), Microsoft.Xna.Framework.Input.Mouse.GetState());

    /// <summary>Advances one frame with the given device states (used directly by tests).</summary>
    public void Update(KeyboardState keyboard, MouseState mouse)
    {
        PreviousKeyboard = Keyboard;
        PreviousMouse = Mouse;
        Keyboard = keyboard;
        Mouse = mouse;
        _typedCharacters.Clear();
        _typedCharacters.AddRange(_pendingCharacters);
        _pendingCharacters.Clear();
    }

    public bool IsDown(Keys key) => Keyboard.IsKeyDown(key);
    public bool WasPressed(Keys key) => Keyboard.IsKeyDown(key) && PreviousKeyboard.IsKeyUp(key);

    public bool Ctrl => IsDown(Keys.LeftControl) || IsDown(Keys.RightControl);
    public bool Shift => IsDown(Keys.LeftShift) || IsDown(Keys.RightShift);
    public bool Alt => IsDown(Keys.LeftAlt) || IsDown(Keys.RightAlt);

    public Vector2 MousePosition => new(Mouse.X, Mouse.Y);
    public Vector2 MouseDelta => new(Mouse.X - PreviousMouse.X, Mouse.Y - PreviousMouse.Y);

    public bool LeftDown => Mouse.LeftButton == ButtonState.Pressed;
    public bool LeftPressed => Mouse.LeftButton == ButtonState.Pressed && PreviousMouse.LeftButton == ButtonState.Released;
    public bool LeftReleased => Mouse.LeftButton == ButtonState.Released && PreviousMouse.LeftButton == ButtonState.Pressed;

    /// <summary>Wheel movement in notches since last frame (positive = away from the user).</summary>
    public float WheelNotches => (Mouse.ScrollWheelValue - PreviousMouse.ScrollWheelValue) / 120f;
}
