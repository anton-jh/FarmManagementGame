using FarmGame.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop;

/// <summary>What the window shows: the map, or an error when the map couldn't be loaded.</summary>
public interface IScreen : IDisposable
{
    void SetViewport(Point viewportSizePx);

    /// <param name="mouseActive">The window has focus and the cursor is inside it.</param>
    void Update(InputState input, float deltaSeconds, bool mouseActive);

    void Draw(SpriteBatch spriteBatch);
}
