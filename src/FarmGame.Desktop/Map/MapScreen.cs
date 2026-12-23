using FarmGame.Core.World;
using FarmGame.Desktop.Camera;
using FarmGame.Desktop.Hud;
using FarmGame.Desktop.Input;
using FarmGame.Desktop.Screens;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Map;

/// <summary>The game view: the loaded map with camera navigation and the HUD.</summary>
public sealed class MapScreen : IScreen
{
    private readonly ScreenContext _context;
    private readonly WorldMap _world;
    private readonly MapRenderer _renderer;
    private readonly Camera2D _camera;
    private readonly CameraController _cameraController;
    private readonly HudOverlay _hud;
    private readonly FrameRateCounter _frameRate = new();
    private Vector2? _cursorScreen;

    /// <param name="renderer">Owned by this screen from here on.</param>
    public MapScreen(ScreenContext context, WorldMap world, MapRenderer renderer)
    {
        _context = context;
        _world = world;
        _renderer = renderer;
        _camera = new Camera2D(new Vector2(_world.WidthPx, _world.HeightPx), context.ViewportSizePx);
        _cameraController = new CameraController(_camera);
        _hud = new HudOverlay(context.Ui);
    }

    public void SetViewport(Point viewportSizePx) => _camera.SetViewport(viewportSizePx);

    public void Update(InputState input, float deltaSeconds, bool mouseActive)
    {
        if (input.WasPressed(Keys.Escape))
        {
            _context.Screens.PopToRoot();
            return;
        }
        if (input.WasPressed(Keys.F1)) _hud.ShowControls = !_hud.ShowControls;
        _cameraController.Update(input, deltaSeconds, mouseActive);
        _cursorScreen = mouseActive ? input.MousePosition : null;
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        _frameRate.CountFrame();
        _renderer.Draw(spriteBatch, _camera);
        _hud.Draw(spriteBatch, _camera, _world, _cursorScreen, _frameRate.FramesPerSecond);
    }

    public void Dispose() => _renderer.Dispose();
}
