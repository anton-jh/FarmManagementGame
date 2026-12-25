using FarmGame.Desktop.Editor;
using FarmGame.Desktop.Input;
using FarmGame.Desktop.Map;
using FarmGame.Desktop.Screens;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Menu;

/// <summary>The first screen: start a game, edit or make a map, or quit. Esc quits.</summary>
public sealed class MainMenuScreen : IScreen
{
    private const int ColumnWidthPx = 260;

    private readonly ScreenContext _context;
    private readonly UiRoot _ui;
    private readonly Label _title;
    private readonly Button[] _buttons;
    private readonly NewMapFlow _newMap;
    private readonly Label _busy;

    public MainMenuScreen(ScreenContext context)
    {
        _context = context;
        _ui = new UiRoot(context.Ui);
        _title = new Label(context.Ui, "Farm Management Game");

        var newGame = new Button("New game") { Primary = true };
        newGame.Clicked += () => context.Screens.Push(new MapPickerScreen(context, "New game", "Start", playableOnly: true,
            (map, renderer) => new MapScreen(context, map, renderer)));
        var editMap = new Button("Map editor");
        editMap.Clicked += () => context.Screens.Push(new MapPickerScreen(context, "Map editor", "Edit", playableOnly: false,
            (map, renderer) => new EditorScreen(context, map, renderer)));
        _newMap = new NewMapFlow(context, _ui);
        var newMap = new Button("New map from image...");
        newMap.Clicked += _newMap.Start;
        var quit = new Button("Quit");
        quit.Clicked += context.Screens.Quit;
        _buttons = [newGame, editMap, newMap, quit];
        _busy = new Label(context.Ui, "Copying the image...") { Colour = UiStyle.MutedTextColour, Visible = false };

        _ui.Add(_title);
        foreach (var button in _buttons) _ui.Add(button);
        _ui.Add(_busy);
    }

    public void SetViewport(Point viewportSizePx)
    {
        var ui = _context.Ui;
        var height = ui.ControlHeightPx * 2 + _buttons.Length * (ui.ControlHeightPx + UiStyle.SpacingPx);
        var x = (viewportSizePx.X - ColumnWidthPx) / 2;
        var y = (viewportSizePx.Y - height) / 2;
        _title.Bounds = new Rectangle(x, y, ColumnWidthPx, ui.ControlHeightPx);
        y += ui.ControlHeightPx * 2;
        foreach (var button in _buttons)
        {
            button.Bounds = new Rectangle(x, y, ColumnWidthPx, ui.ControlHeightPx);
            y += ui.ControlHeightPx + UiStyle.SpacingPx;
        }
        _busy.Bounds = new Rectangle(x, y, ColumnWidthPx, ui.ControlHeightPx);
        _ui.SetViewport(viewportSizePx);
    }

    public void Update(InputState input, float deltaSeconds, bool mouseActive)
    {
        _newMap.Update();
        foreach (var button in _buttons) button.Enabled = !_newMap.IsBusy;
        _busy.Visible = _newMap.IsBusy;
        _ui.Update(input, deltaSeconds, mouseActive);
        if (_ui.CapturedKeyboard || _newMap.IsBusy) return;
        if (input.WasPressed(Keys.Escape)) _context.Screens.Quit();
    }

    public void Draw(SpriteBatch spriteBatch) => _ui.Draw(spriteBatch);

    public void Dispose()
    {
    }
}
