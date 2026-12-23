using FarmGame.Core.World;
using FarmGame.Desktop.Errors;
using FarmGame.Desktop.Input;
using FarmGame.Desktop.Map;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop;

/// <summary>
/// MonoGame host: visualises world state and handles input (01-architecture).
/// Owns no simulation logic of its own.
/// </summary>
public sealed class FarmGameApp : Game
{
    private const string WindowTitle = "Farm Management Game";

    private readonly GraphicsDeviceManager _graphics;
    private readonly string _mapPath;
    private readonly InputState _input = new();

    private SpriteBatch _spriteBatch = null!;
    private UiStyle _ui = null!;
    private IScreen _screen = null!;

    public FarmGameApp(string mapPath)
    {
        _mapPath = mapPath;
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = 1600,
            PreferredBackBufferHeight = 900,
            SynchronizeWithVerticalRetrace = true,
            HardwareModeSwitch = false, // F11 = borderless fullscreen
        };
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
        Window.Title = WindowTitle;
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _ui = new UiStyle(GraphicsDevice, Content.Load<SpriteFont>("Fonts/Hud"));
        _screen = CreateMapScreen();
        Window.ClientSizeChanged += (_, _) => _screen.SetViewport(ViewportSizePx);
    }

    private IScreen CreateMapScreen()
    {
        try
        {
            var map = MapLoader.Load(_mapPath);
            Window.Title = $"{WindowTitle} — {map.World.Name}";
            return new MapScreen(GraphicsDevice, map, _ui, ViewportSizePx);
        }
        catch (MapLoadException ex)
        {
            ErrorLog.Write("Map load failed", ex);
            return new ErrorScreen(_ui, ViewportSizePx, "Couldn't load the map.", $"{ex.FilePath}{Environment.NewLine}{ex.Reason}");
        }
    }

    protected override void UnloadContent()
    {
        _screen.Dispose();
        _ui.Dispose();
        _spriteBatch.Dispose();
    }

    protected override void Update(GameTime gameTime)
    {
        _input.Update();

        if (_input.WasPressed(Keys.Escape)) Exit();
        if (_input.WasPressed(Keys.F11)) _graphics.ToggleFullScreen();

        _screen.Update(_input, (float)gameTime.ElapsedGameTime.TotalSeconds, IsActive && MouseInWindow);

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(UiStyle.BackgroundColour);
        _screen.Draw(_spriteBatch);
        base.Draw(gameTime);
    }

    private Point ViewportSizePx => new(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);

    private bool MouseInWindow =>
        _input.Mouse.X >= 0 && _input.Mouse.Y >= 0 && _input.Mouse.X < ViewportSizePx.X && _input.Mouse.Y < ViewportSizePx.Y;
}
