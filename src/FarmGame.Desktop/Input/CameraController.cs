using FarmGame.Desktop.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Input;

/// <summary>
/// Map navigation:
/// WASD / arrows pan (Shift = faster), right- or middle-drag pans, mouse wheel zooms at the cursor,
/// Q / E or PageUp / PageDown zoom at the screen centre, Home fits the whole map.
/// </summary>
public sealed class CameraController(Camera2D camera)
{
    /// <summary>Keyboard pan speed in screen pixels per second, so it feels the same at any zoom.</summary>
    public float PanSpeed { get; set; } = 900f;

    public float WheelZoomStep { get; set; } = 1.2f;

    /// <summary>Keyboard zoom rate: multiplier per second while held.</summary>
    public float KeyZoomRate { get; set; } = 3f;

    public void Update(InputState input, float deltaSeconds, bool mouseInWindow)
    {
        // Keyboard pan.
        var direction = Vector2.Zero;
        if (input.IsDown(Keys.A) || input.IsDown(Keys.Left)) direction.X -= 1;
        if (input.IsDown(Keys.D) || input.IsDown(Keys.Right)) direction.X += 1;
        if (input.IsDown(Keys.W) || input.IsDown(Keys.Up)) direction.Y -= 1;
        if (input.IsDown(Keys.S) || input.IsDown(Keys.Down)) direction.Y += 1;
        if (direction != Vector2.Zero)
        {
            var fast = input.IsDown(Keys.LeftShift) || input.IsDown(Keys.RightShift) ? 3f : 1f;
            camera.PanScreen(Vector2.Normalize(direction) * PanSpeed * fast * deltaSeconds);
        }

        // Keyboard zoom around the screen centre.
        var centre = new Vector2(camera.ViewportSize.X, camera.ViewportSize.Y) / 2f;
        if (input.IsDown(Keys.E) || input.IsDown(Keys.PageUp) || input.IsDown(Keys.OemPlus) || input.IsDown(Keys.Add))
            camera.ZoomAt(centre, MathF.Pow(KeyZoomRate, deltaSeconds));
        if (input.IsDown(Keys.Q) || input.IsDown(Keys.PageDown) || input.IsDown(Keys.OemMinus) || input.IsDown(Keys.Subtract))
            camera.ZoomAt(centre, MathF.Pow(KeyZoomRate, -deltaSeconds));

        if (input.WasPressed(Keys.Home)) camera.FitToWorld();

        if (!mouseInWindow) return;

        // Drag to pan: the world point under the cursor stays under the cursor.
        var dragging = input.Mouse.RightButton == ButtonState.Pressed || input.Mouse.MiddleButton == ButtonState.Pressed;
        var wasDragging = input.PreviousMouse.RightButton == ButtonState.Pressed || input.PreviousMouse.MiddleButton == ButtonState.Pressed;
        if (dragging && wasDragging && input.MouseDelta != Vector2.Zero)
            camera.PanScreen(-input.MouseDelta);

        // Wheel zoom at the cursor.
        if (input.WheelNotches != 0)
            camera.ZoomAt(input.MousePosition, MathF.Pow(WheelZoomStep, input.WheelNotches));
    }
}
