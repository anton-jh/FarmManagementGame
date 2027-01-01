using Godot;

namespace FarmGame.Client.Dev;

/// <summary>
/// Clicks, moves the pointer and presses keys as a player would, so that pictures can show menus. Each step is a word:
/// <c>left:500,400</c> and <c>right:500,400</c> for clicks, <c>double:500,400</c> for a double click, <c>drag:500,400</c> and <c>drop:500,400</c> for the left
/// button, <c>turn:200,-50</c> for dragging that far with the middle button, <c>point:500,400</c> for the pointer, <c>hold:Shift</c> and <c>release:Shift</c> for a key.
/// </summary>
public sealed class DevInput(string steps)
{
    /// <summary>Between two steps, so that the game has shown what the last one did.</summary>
    private const int FramesPerStep = 4;

    private readonly Queue<string> _steps = new(steps.Split(' ', StringSplitOptions.RemoveEmptyEntries));
    private int _frame;

    public bool IsDone => _steps.Count == 0;

    /// <summary>Call each frame until it is done.</summary>
    public void Update()
    {
        if (++_frame % FramesPerStep != 0 || !_steps.TryDequeue(out var step)) return;
        var (kind, value) = step.Split(':') is [var before, var after] ? (before, after) : throw new FormatException($"'{step}' isn't a step such as left:500,400.");
        switch (kind)
        {
            case "left":
                Press(MouseButton.Left, DevOptions.Point(value), true, false);
                break;
            case "double":
                Press(MouseButton.Left, DevOptions.Point(value), true, false);
                Input.ParseInputEvent(ButtonEvent(MouseButton.Left, DevOptions.Point(value), true, isDouble: true));
                Input.ParseInputEvent(ButtonEvent(MouseButton.Left, DevOptions.Point(value), false));
                break;
            case "right":
                Press(MouseButton.Right, DevOptions.Point(value), true, false);
                break;
            case "drag":
                Press(MouseButton.Left, DevOptions.Point(value), true);
                break;
            case "drop":
                Press(MouseButton.Left, DevOptions.Point(value), false);
                break;
            case "turn":
                Turn(DevOptions.Point(value));
                break;
            case "point":
                Point(DevOptions.Point(value));
                break;
            case "hold":
            case "release":
                var key = Enum.Parse<Key>(value);
                Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = kind == "hold" });
                break;
            default:
                throw new FormatException($"'{kind}' isn't something to do.");
        }
    }

    /// <param name="states">Whether the button is pressed or let go, one after the other.</param>
    private static void Press(MouseButton button, Vector2 at, params ReadOnlySpan<bool> states)
    {
        Point(at);
        foreach (var isPressed in states) Input.ParseInputEvent(ButtonEvent(button, at, isPressed));
    }

    private static void Turn(Vector2 by)
    {
        var at = DisplayServer.WindowGetSize() / 2;
        Press(MouseButton.Middle, at, true);
        Input.ParseInputEvent(new InputEventMouseMotion { Position = at + by, GlobalPosition = at + by, Relative = by, ButtonMask = MouseButtonMask.Middle });
        Press(MouseButton.Middle, at + by, false);
    }

    private static InputEventMouseButton ButtonEvent(MouseButton button, Vector2 at, bool isPressed, bool isDouble = false) =>
        new() { ButtonIndex = button, Pressed = isPressed, DoubleClick = isDouble, Position = at, GlobalPosition = at };

    private static void Point(Vector2 at) => Input.ParseInputEvent(new InputEventMouseMotion { Position = at, GlobalPosition = at });
}
