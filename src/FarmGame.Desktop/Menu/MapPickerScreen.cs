using System.Globalization;
using FarmGame.Core.Maps;
using FarmGame.Desktop.Errors;
using FarmGame.Desktop.Input;
using FarmGame.Desktop.Map;
using FarmGame.Desktop.Screens;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Menu;

/// <summary>
/// Lists the maps in the player's map folder with their state. Choosing one loads it and opens it in the screen
/// <c>openMap</c> makes. Keys: Up/Down select, Enter chooses, Delete deletes (after confirming), Esc goes back.
/// </summary>
public sealed class MapPickerScreen : IScreen
{
    private const int MaxPanelWidthPx = 900;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private readonly ScreenContext _context;
    private readonly bool _playableOnly;
    private readonly Func<CheckedMap, MapRenderer, IScreen> _openMap;
    private readonly UiRoot _ui;
    private readonly Label _title;
    private readonly Label _folder;
    private readonly ListView _list;
    private readonly Label _detail;
    private readonly Button _choose;
    private readonly Button _delete = new("Delete");
    private readonly Button _back = new("Back");
    private IReadOnlyList<MapListing> _maps = [];

    /// <param name="playableOnly">Only maps without problems can be chosen.</param>
    /// <param name="openMap">Makes the screen that takes over a loaded map; that screen owns the renderer.</param>
    public MapPickerScreen(ScreenContext context, string title, string chooseText, bool playableOnly, Func<CheckedMap, MapRenderer, IScreen> openMap)
    {
        _context = context;
        _playableOnly = playableOnly;
        _openMap = openMap;
        var ui = context.Ui;
        _ui = new UiRoot(ui);

        _title = new Label(ui, title);
        _folder = new Label(ui, $"Maps folder: {context.Maps.RootPath}") { Colour = UiStyle.MutedTextColour };
        _list = new ListView(ui,
        [
            new ListColumn("Name", 0.4f),
            new ListColumn("Size", 0.2f),
            new ListColumn("Area", 0.15f),
            new ListColumn("Status", 0.25f),
        ])
        {
            EmptyText = "No maps yet.",
        };
        _detail = new Label(ui, "") { Colour = UiStyle.WarningColour };
        _choose = new Button(chooseText) { Primary = true };

        _list.SelectionChanged += UpdateButtons;
        _list.Activated += _ => ChooseSelected();
        _choose.Clicked += ChooseSelected;
        _delete.Clicked += ConfirmDeleteSelected;
        _back.Clicked += context.Screens.Pop;

        _ui.Add(_title);
        _ui.Add(_folder);
        _ui.Add(_list);
        _ui.Add(_detail);
        _ui.Add(_choose);
        _ui.Add(_delete);
        _ui.Add(_back);

        Refresh();
    }

    public void SetViewport(Point viewportSizePx)
    {
        var ui = _context.Ui;
        var row = ui.ControlHeightPx;
        var width = Math.Min(MaxPanelWidthPx, viewportSizePx.X - UiStyle.MarginPx * 2);
        var x = (viewportSizePx.X - width) / 2;
        var top = UiStyle.MarginPx * 4;
        var bottom = viewportSizePx.Y - UiStyle.MarginPx * 4;

        _title.Bounds = new Rectangle(x, top, width, row);
        _folder.Bounds = new Rectangle(x, top + row, width, row);
        var buttonsY = bottom - row;
        var detailY = buttonsY - UiStyle.SpacingPx - row;
        var listTop = top + row * 2 + UiStyle.SpacingPx;
        _list.Bounds = new Rectangle(x, listTop, width, Math.Max(row * 2, detailY - UiStyle.SpacingPx - listTop));
        _detail.Bounds = new Rectangle(x, detailY, width, row);

        var chooseWidth = ui.ButtonWidthPx(_choose.Text);
        var deleteWidth = ui.ButtonWidthPx(_delete.Text);
        var backWidth = ui.ButtonWidthPx(_back.Text);
        _back.Bounds = new Rectangle(x, buttonsY, backWidth, row);
        _choose.Bounds = new Rectangle(x + width - chooseWidth, buttonsY, chooseWidth, row);
        _delete.Bounds = new Rectangle(_choose.Bounds.X - UiStyle.SpacingPx - deleteWidth, buttonsY, deleteWidth, row);
        _ui.SetViewport(viewportSizePx);
    }

    public void Update(InputState input, float deltaSeconds, bool mouseActive)
    {
        _ui.Update(input, deltaSeconds, mouseActive);
        if (_ui.CapturedKeyboard) return;

        if (input.WasPressed(Keys.Escape)) _back.Click();
        else if (input.WasPressed(Keys.Up)) _list.MoveSelection(-1);
        else if (input.WasPressed(Keys.Down)) _list.MoveSelection(1);
        else if (input.WasPressed(Keys.Enter)) _choose.Click();
        else if (input.WasPressed(Keys.Delete)) _delete.Click();
    }

    public void Draw(SpriteBatch spriteBatch) => _ui.Draw(spriteBatch);

    /// <summary>The maps may have changed while another screen was open.</summary>
    public void OnResumed() => Refresh();

    public void Dispose()
    {
    }

    private MapListing? Selected => _list.SelectedIndex >= 0 ? _maps[_list.SelectedIndex] : null;

    private void Refresh()
    {
        var selectedId = Selected?.Id;
        try
        {
            _maps = _context.Maps.List();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write($"Listing maps in '{_context.Maps.RootPath}' failed", ex);
            _maps = [];
            _ui.ShowDialog(Dialog.Message("Couldn't read the maps folder.", _context.Maps.RootPath));
        }

        _list.SetRows(_maps.Select(ToRow).ToArray());
        var index = selectedId is { } id ? IndexOf(id) : -1;
        if (index >= 0) _list.Select(index);
        UpdateButtons();
    }

    private int IndexOf(MapId id)
    {
        for (var i = 0; i < _maps.Count; i++)
            if (_maps[i].Id == id) return i;
        return -1;
    }

    private static ListRow ToRow(MapListing listing)
    {
        var (status, warning) = MapStatus.Of(listing);
        if (listing.Map?.Definition.MetresPerPixel is not { } metresPerPixel)
            return new ListRow([new ListCell(listing.Name), new ListCell(""), new ListCell(""), new ListCell(status, warning)]);

        var header = listing.Map.Header;
        var widthKm = header.WidthPx * metresPerPixel / 1000;
        var heightKm = header.HeightPx * metresPerPixel / 1000;
        return new ListRow(
        [
            new ListCell(listing.Name),
            new ListCell(string.Create(Inv, $"{widthKm:0.0} × {heightKm:0.0} km")),
            new ListCell(string.Create(Inv, $"{widthKm * heightKm * 100:N0} ha")),
            new ListCell(status, warning),
        ]);
    }

    private bool CanChoose(MapListing? listing) => listing?.Map is { } map && (map.IsPlayable || !_playableOnly);

    private void UpdateButtons()
    {
        _choose.Enabled = CanChoose(Selected);
        _delete.Enabled = Selected is not null;
        _detail.Text = Selected switch
        {
            { Map: null } listing => listing.LoadError ?? "",
            { Map: { } map } => MapStatus.ProblemSummary(map),
            null => "",
        };
    }

    private void ChooseSelected()
    {
        if (Selected is not { } map || !CanChoose(map)) return;
        _context.Screens.Push(new MapLoadingScreen(_context, map, _playableOnly, _openMap,
            reason => _ui.ShowDialog(Dialog.Message("Couldn't load the map.", reason))));
    }

    private void ConfirmDeleteSelected()
    {
        if (Selected is not { } map) return;
        _ui.ShowDialog(new Dialog(
            $"Delete '{map.Name}'?",
            $"Its folder and everything in it, including the map image, will be deleted. This can't be undone.{Environment.NewLine}{_context.Maps.FolderPath(map.Id)}",
            new DialogButton("Cancel", null, DialogButtonRole.Cancel),
            new DialogButton("Delete", () => Delete(map))));
    }

    private void Delete(MapListing map)
    {
        try
        {
            _context.Maps.Delete(map.Id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write($"Deleting map '{map.Id}' failed", ex);
            _ui.ShowDialog(Dialog.Message("Couldn't delete the map.", _context.Maps.FolderPath(map.Id)));
        }
        Refresh();
    }
}
