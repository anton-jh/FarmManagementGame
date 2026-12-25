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

    /// <summary>
    /// The player is closing the window. Return true to keep the game running, such as to ask about unsaved work
    /// first; the screen then calls <see cref="ScreenStack.Quit"/> itself if the player still wants to quit.
    /// </summary>
    bool HoldQuit() => false;

    /// <summary>The screen above this one was closed, so this one is on top again.</summary>
    void OnResumed()
    {
    }
}
