using FarmGame.Core.Maps;
using FarmGame.Core.World;
using FarmGame.Desktop.Camera;
using FarmGame.Desktop.Hud;
using FarmGame.Desktop.Input;
using FarmGame.Desktop.Map.Overlays;
using FarmGame.Desktop.Screens;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Map;

/// <summary>The game view: the loaded map and its content, with camera navigation and the HUD. Tab shows or hides the map content.</summary>
public sealed class MapScreen : IScreen
{
    private readonly ScreenContext _context;
    private readonly WorldMap _world;
    private readonly FieldLayer _fields;
    private readonly MapRenderer _renderer;
    private readonly MapOverlay _overlay;
    private readonly Camera2D _camera;
    private readonly CameraController _cameraController;
    private readonly HudOverlay _hud;
    private readonly FrameRateCounter _frameRate = new();
    private Vector2? _cursorScreen;

    /// <param name="map">Must be playable.</param>
    /// <param name="renderer">Owned by this screen from here on.</param>
    public MapScreen(ScreenContext context, CheckedMap map, MapRenderer renderer)
    {
        _context = context;
        _world = map.ToWorld();
        _fields = map.Fields;
        _renderer = renderer;
        _overlay = new MapOverlay(context.Device, context.Ui);
        _overlay.Update(map.Definition, map.Fields);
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
        if (input.WasPressed(Keys.Tab)) _overlay.Visible = !_overlay.Visible;
        _cameraController.Update(input, deltaSeconds, mouseActive, keyboardActive: true);
        _cursorScreen = mouseActive ? input.MousePosition : null;
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        _frameRate.CountFrame();
        _renderer.Draw(spriteBatch, _camera);
        _overlay.Draw(spriteBatch, _camera);
        _hud.Draw(spriteBatch, _camera, _world, _fields, _cursorScreen, _frameRate.FramesPerSecond);
    }

    public void Dispose()
    {
        _overlay.Dispose();
        _renderer.Dispose();
    }
}
