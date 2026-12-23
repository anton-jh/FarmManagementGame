using System.Diagnostics;
using FarmGame.Core.World;
using FarmGame.Desktop.Input;
using FarmGame.Desktop.Rendering;
using FarmGame.Desktop.UI;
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
    private readonly GraphicsDeviceManager _graphics;
    private readonly string _mapPath;
    private readonly InputState _input = new();

    private SpriteBatch _spriteBatch = null!;
    private Texture2D _pixel = null!;
    private WorldMap _world = null!;
    private MapRenderer _mapRenderer = null!;
    private Camera2D _camera = null!;
    private CameraController _cameraController = null!;
    private Hud _hud = null!;

    private readonly Stopwatch _fpsClock = Stopwatch.StartNew();
    private int _framesSinceSample;
    private double _fps;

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
        Window.Title = "Farm Management Game";
    }

    protected override void LoadContent()
    {
        _spriteBatch = new SpriteBatch(GraphicsDevice);
        _pixel = new Texture2D(GraphicsDevice, 1, 1);
        _pixel.SetData([Color.White]);

        var loaded = MapLoader.Load(_mapPath);
        _world = loaded.World;
        _mapRenderer = new MapRenderer(GraphicsDevice, loaded.Imagery);
        // The imagery now lives on the GPU; `loaded` goes out of scope so the CPU copy can be collected.

        _camera = new Camera2D(new Vector2(_world.Width, _world.Height), ViewportSize);
        _cameraController = new CameraController(_camera);
        _hud = new Hud(Content.Load<SpriteFont>("Fonts/Hud"), _pixel);

        Window.Title = $"Farm Management Game — {_world.Name}";
        Window.ClientSizeChanged += (_, _) => _camera.SetViewport(ViewportSize);
    }

    protected override void UnloadContent()
    {
        _mapRenderer.Dispose();
        _pixel.Dispose();
        _spriteBatch.Dispose();
    }

    protected override void Update(GameTime gameTime)
    {
        _input.Update();

        if (_input.WasPressed(Keys.Escape)) Exit();
        if (_input.WasPressed(Keys.F11)) _graphics.ToggleFullScreen();
        if (_input.WasPressed(Keys.F1)) _hud.ShowControls = !_hud.ShowControls;

        _cameraController.Update(_input, (float)gameTime.ElapsedGameTime.TotalSeconds, IsActive && MouseInWindow);

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(24, 26, 28));

        _mapRenderer.Draw(_spriteBatch, _camera);
        _hud.Draw(_spriteBatch, _camera, _world, MouseInWindow ? _input.MousePosition : null, _fps);

        SampleFps();
        base.Draw(gameTime);
    }

    private Point ViewportSize => new(GraphicsDevice.Viewport.Width, GraphicsDevice.Viewport.Height);

    private bool MouseInWindow =>
        _input.Mouse.X >= 0 && _input.Mouse.Y >= 0 && _input.Mouse.X < ViewportSize.X && _input.Mouse.Y < ViewportSize.Y;

    private void SampleFps()
    {
        _framesSinceSample++;
        var elapsed = _fpsClock.Elapsed.TotalSeconds;
        if (elapsed < 0.5) return;
        _fps = _framesSinceSample / elapsed;
        _framesSinceSample = 0;
        _fpsClock.Restart();
    }
}
