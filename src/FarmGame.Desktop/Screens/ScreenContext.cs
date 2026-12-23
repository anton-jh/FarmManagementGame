using FarmGame.Core.Maps;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Screens;

/// <summary>What every screen needs from the app.</summary>
public sealed record ScreenContext(GraphicsDevice Device, UiStyle Ui, ScreenStack Screens, MapLibrary Maps)
{
    public Point ViewportSizePx => new(Device.Viewport.Width, Device.Viewport.Height);
}
