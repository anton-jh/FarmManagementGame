using FarmGame.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Camera;

/// <summary>
/// Map navigation:
/// WASD / arrows pan (Shift = faster), right- or middle-drag pans, mouse wheel zooms at the cursor,
/// Q / E or PageUp / PageDown zoom at the screen centre, Home fits the whole map.
/// Keys are ignored while Ctrl or Alt is held, so they stay free for shortcuts such as Ctrl+S.
/// </summary>
public sealed class CameraController(Camera2D camera)
{
    // Pan speed is in screen pixels so it feels the same at any zoom.
    private const float PanSpeedScreenPxPerSecond = 900f;
    private const float FastPanMultiplier = 3f;
    private const float WheelZoomFactorPerNotch = 1.2f;
    private const float KeyZoomFactorPerSecond = 3f;

    /// <param name="keyboardActive">False while the UI has the keyboard.</param>
    public void Update(InputState input, float deltaSeconds, bool mouseActive, bool keyboardActive)
    {
        if (keyboardActive && !input.Ctrl && !input.Alt) UpdateKeys(input, deltaSeconds);
        if (mouseActive) UpdateMouse(input);
    }

    private void UpdateKeys(InputState input, float deltaSeconds)
    {
        // Keyboard pan.
        var direction = Vector2.Zero;
        if (input.IsDown(Keys.A) || input.IsDown(Keys.Left)) direction.X -= 1;
        if (input.IsDown(Keys.D) || input.IsDown(Keys.Right)) direction.X += 1;
        if (input.IsDown(Keys.W) || input.IsDown(Keys.Up)) direction.Y -= 1;
        if (input.IsDown(Keys.S) || input.IsDown(Keys.Down)) direction.Y += 1;
        if (direction != Vector2.Zero)
        {
            var fast = input.IsDown(Keys.LeftShift) || input.IsDown(Keys.RightShift) ? FastPanMultiplier : 1f;
            camera.PanScreen(Vector2.Normalize(direction) * PanSpeedScreenPxPerSecond * fast * deltaSeconds);
        }

        // Keyboard zoom around the screen centre.
        var centre = new Vector2(camera.ViewportSizePx.X, camera.ViewportSizePx.Y) / 2f;
        if (input.IsDown(Keys.E) || input.IsDown(Keys.PageUp) || input.IsDown(Keys.OemPlus) || input.IsDown(Keys.Add))
            camera.ZoomAt(centre, MathF.Pow(KeyZoomFactorPerSecond, deltaSeconds));
        if (input.IsDown(Keys.Q) || input.IsDown(Keys.PageDown) || input.IsDown(Keys.OemMinus) || input.IsDown(Keys.Subtract))
            camera.ZoomAt(centre, MathF.Pow(KeyZoomFactorPerSecond, -deltaSeconds));

        if (input.WasPressed(Keys.Home)) camera.FitToWorld();
    }

    private void UpdateMouse(InputState input)
    {
        // Drag to pan: the world point under the cursor stays under the cursor.
        var dragging = input.Mouse.RightButton == ButtonState.Pressed || input.Mouse.MiddleButton == ButtonState.Pressed;
        var wasDragging = input.PreviousMouse.RightButton == ButtonState.Pressed || input.PreviousMouse.MiddleButton == ButtonState.Pressed;
        if (dragging && wasDragging && input.MouseDelta != Vector2.Zero)
            camera.PanScreen(-input.MouseDelta);

        // Wheel zoom at the cursor.
        if (input.WheelNotches != 0)
            camera.ZoomAt(input.MousePosition, MathF.Pow(WheelZoomFactorPerNotch, input.WheelNotches));
    }
}
