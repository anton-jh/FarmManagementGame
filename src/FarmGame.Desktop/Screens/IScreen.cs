using FarmGame.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Screens;

/// <summary>One full-window screen: a menu, the map view, a loading screen. Lives on a <see cref="ScreenStack"/>.</summary>
public interface IScreen : IDisposable
{
    void SetViewport(Point viewportSizePx);

    /// <param name="mouseActive">The window has focus and the cursor is inside it.</param>
    void Update(InputState input, float deltaSeconds, bool mouseActive);

    void Draw(SpriteBatch spriteBatch);

    /// <summary>The screen above this one was closed, so this one is on top again.</summary>
    void OnResumed()
    {
    }
}
