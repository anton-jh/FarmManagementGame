using FarmGame.Core.Maps;
using FarmGame.Desktop.Input;
using FarmGame.Desktop.Menu;
using FarmGame.Desktop.Screens;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop;

/// <summary>
/// MonoGame host: runs the screen stack, visualises world state and handles input (01-architecture).
/// Owns no simulation logic of its own.
/// </summary>
public sealed class FarmGameApp : Game
{
    private const string WindowTitle = "Farm Management Game";

    private readonly GraphicsDeviceManager _graphics;
    private readonly InputState _input = new();

    private SpriteBatch _spriteBatch = null!;
    private UiStyle _ui = null!;
    private ScreenStack _screens = null!;

    public FarmGameApp()
    {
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
        _screens = new ScreenStack(ViewportSizePx);
        var rules = MapRules.LoadFile(Path.Combine(AppContext.BaseDirectory, "data", "map-rules.json"));
        var context = new ScreenContext(GraphicsDevice, _ui, _screens, new MapLibrary(MapLibrary.DefaultRootPath, rules));
        _screens.Push(new MainMenuScreen(context));
        _screens.ApplyPending();
        Window.ClientSizeChanged += (_, _) => _screens.SetViewport(ViewportSizePx);
        Window.TextInput += (_, e) => _input.AddTypedCharacter(e.Character);
        Exiting += (_, e) => e.Cancel = !_screens.QuitRequested && _screens.Current.HoldQuit();
    }

    protected override void UnloadContent()
    {
        _screens.Dispose();
        _ui.Dispose();
        _spriteBatch.Dispose();
    }

    protected override void Update(GameTime gameTime)
    {
        _input.Update();
        if (_input.WasPressed(Keys.F11)) _graphics.ToggleFullScreen();

        _screens.Current.Update(_input, (float)gameTime.ElapsedGameTime.TotalSeconds, IsActive && MouseInWindow);
        _screens.ApplyPending();
        if (_screens.QuitRequested) Exit();

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(UiStyle.BackgroundColour);
        _screens.Current.Draw(_spriteBatch);
        base.Draw(gameTime);
    }

    private Point ViewportSizePx => new(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);

    private bool MouseInWindow =>
        _input.Mouse.X >= 0 && _input.Mouse.Y >= 0 && _input.Mouse.X < ViewportSizePx.X && _input.Mouse.Y < ViewportSizePx.Y;
}
