using FarmGame.Core.Maps;
using FarmGame.Desktop.Errors;
using FarmGame.Desktop.Input;
using FarmGame.Desktop.Screens;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Map;

/// <summary>Shows progress while a map loads, then replaces itself with the screen that uses the map.</summary>
public sealed class MapLoadingScreen : IScreen
{
    /// <summary>Main-thread time per frame spent uploading tiles; the rest of the frame keeps the screen responsive.</summary>
    private static readonly TimeSpan UploadBudgetPerFrame = TimeSpan.FromMilliseconds(8);

    private const int PanelWidthPx = 480;

    private readonly ScreenContext _context;
    private readonly MapListing _map;
    private readonly bool _playableOnly;
    private readonly Func<CheckedMap, MapRenderer, IScreen> _createScreen;
    private readonly Action<string> _onFailed;
    private readonly MapImageryLoader _loader;
    private readonly UiRoot _ui;
    private readonly Label _title;
    private readonly Label _phase;
    private readonly ProgressBar _progress = new();
    private readonly Button _cancel = new("Cancel");
    private bool _done;

    /// <param name="playableOnly">Refuse the map if it has problems, which it may have gained since it was listed.</param>
    /// <param name="createScreen">Makes the screen that takes over the map; it then owns the renderer.</param>
    /// <param name="onFailed">Called with a plain-words reason when the map can't be loaded, after this screen has closed itself.</param>
    public MapLoadingScreen(ScreenContext context, MapListing map, bool playableOnly, Func<CheckedMap, MapRenderer, IScreen> createScreen, Action<string> onFailed)
    {
        _context = context;
        _map = map;
        _playableOnly = playableOnly;
        _createScreen = createScreen;
        _onFailed = onFailed;
        _loader = new MapImageryLoader(context.Device, map.DefinitionPath, context.Maps.Rules);

        _ui = new UiRoot(context.Ui);
        _title = new Label(context.Ui, $"Loading {map.Name}");
        _phase = new Label(context.Ui, "") { Colour = UiStyle.MutedTextColour };
        _cancel.Clicked += Cancel;
        _ui.Add(_title);
        _ui.Add(_phase);
        _ui.Add(_progress);
        _ui.Add(_cancel);
    }

    public void SetViewport(Point viewportSizePx)
    {
        var ui = _context.Ui;
        var width = Math.Min(PanelWidthPx, viewportSizePx.X - UiStyle.MarginPx * 2);
        var x = (viewportSizePx.X - width) / 2;
        var y = viewportSizePx.Y / 2 - ui.ControlHeightPx * 2;
        _title.Bounds = new Rectangle(x, y, width, ui.ControlHeightPx);
        _phase.Bounds = new Rectangle(x, y + ui.ControlHeightPx, width, ui.ControlHeightPx);
        _progress.Bounds = new Rectangle(x + UiStyle.PaddingPx, y + ui.ControlHeightPx * 2, width - UiStyle.PaddingPx * 2, ui.ControlHeightPx / 2);
        var cancelWidth = ui.ButtonWidthPx(_cancel.Text);
        _cancel.Bounds = new Rectangle(x + width - cancelWidth - UiStyle.PaddingPx, y + ui.ControlHeightPx * 3, cancelWidth, ui.ControlHeightPx);
        _ui.SetViewport(viewportSizePx);
    }

    public void Update(InputState input, float deltaSeconds, bool mouseActive)
    {
        _ui.Update(input, deltaSeconds, mouseActive);
        if (_done) return;
        if (input.WasPressed(Keys.Escape))
        {
            Cancel();
            return;
        }

        try
        {
            if (_loader.Pump(UploadBudgetPerFrame))
            {
                _done = true;
                var (map, renderer) = _loader.TakeResult();
                if (_playableOnly && !map.IsPlayable)
                {
                    renderer.Dispose();
                    Fail(MapStatus.ProblemSummary(map));
                    return;
                }
                _context.Screens.Replace(_createScreen(map, renderer));
                return;
            }
        }
        catch (MapLoadException ex)
        {
            ErrorLog.Write($"Loading map '{_map.Id}' failed", ex);
            Fail(ex.Reason);
            return;
        }

        _phase.Text = _loader.IsReadingImage ? "Reading the image" : "Preparing the map";
        _progress.Fraction = _loader.Fraction;
    }

    public void Draw(SpriteBatch spriteBatch) => _ui.Draw(spriteBatch);

    public void Dispose() => _loader.Dispose();

    private void Fail(string reason)
    {
        _done = true;
        _context.Screens.Pop();
        _onFailed(reason);
    }

    private void Cancel()
    {
        if (_done) return;
        _done = true;
        _context.Screens.Pop();
    }
}
