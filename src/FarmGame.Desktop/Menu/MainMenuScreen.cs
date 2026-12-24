using FarmGame.Desktop.Input;
using FarmGame.Desktop.Map;
using FarmGame.Desktop.Screens;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Menu;

/// <summary>The first screen: start a game or quit. Esc quits.</summary>
public sealed class MainMenuScreen : IScreen
{
    private const int ColumnWidthPx = 260;

    private readonly ScreenContext _context;
    private readonly UiRoot _ui;
    private readonly Label _title;
    private readonly Button[] _buttons;

    public MainMenuScreen(ScreenContext context)
    {
        _context = context;
        _ui = new UiRoot(context.Ui);
        _title = new Label(context.Ui, "Farm Management Game");

        var newGame = new Button("New game") { Primary = true };
        newGame.Clicked += () => context.Screens.Push(new MapPickerScreen(context, "New game", "Start", playableOnly: true,
            (map, renderer) => new MapScreen(context, map, renderer)));
        var quit = new Button("Quit");
        quit.Clicked += context.Screens.Quit;
        _buttons = [newGame, quit];

        _ui.Add(_title);
        foreach (var button in _buttons) _ui.Add(button);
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
        _ui.SetViewport(viewportSizePx);
    }

    public void Update(InputState input, float deltaSeconds, bool mouseActive)
    {
        _ui.Update(input, deltaSeconds, mouseActive);
        if (_ui.CapturedKeyboard) return;
        if (input.WasPressed(Keys.Escape)) _context.Screens.Quit();
    }

    public void Draw(SpriteBatch spriteBatch) => _ui.Draw(spriteBatch);

    public void Dispose()
    {
    }
}
