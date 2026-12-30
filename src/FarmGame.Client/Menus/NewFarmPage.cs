using FarmGame.Client.Hud;
using FarmGame.Core.Maps;
using Godot;

namespace FarmGame.Client.Menus;

/// <summary>The player's maps to start a farm on. Those that can't be played say why.</summary>
public sealed partial class NewFarmPage : Control
{
    private readonly MapLibrary _library;
    private readonly Action<string> _chosen;
    private readonly MenuList _list = new();
    private Task<IReadOnlyList<MapListing>>? _reading;

    /// <param name="chosen">Gets the map's <c>map.json</c>.</param>
    public NewFarmPage(MapLibrary library, Action<string> chosen, Action back)
    {
        (_library, _chosen) = (library, chosen);
        SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(new MenuPanel("New farm", _list, MenuFolder.Button("Show maps folder", library.RootPath), MenuPanel.Button("Back (Esc)", back)));
        VisibilityChanged += () =>
        {
            if (Visible) Read();
        };
    }

    public override void _Process(double delta)
    {
        if (_reading is not { IsCompleted: true } done) return;
        _reading = null;
        if (!done.IsCompletedSuccessfully)
        {
            GD.PushError($"The maps in '{_library.RootPath}' couldn't be read: {done.Exception}");
            _list.Say("The maps folder couldn't be read.");
            return;
        }
        if (done.Result.Count == 0)
        {
            _list.Say("There are no maps yet. Each map is a folder in the maps folder.");
            return;
        }
        _list.Clear();
        foreach (var map in done.Result.OrderByDescending(m => m.Map is { IsPlayable: true }))
            _list.Add(map.Name, Describe(map), new RowAction("Start", () => _chosen(map.DefinitionPath), map.Map is { IsPlayable: true }));
    }

    private void Read()
    {
        if (_reading is not null) return;
        _list.Say("Looking for maps…");
        _reading = Task.Run(_library.List);
    }

    private static string Describe(MapListing listing) => listing.Map switch
    {
        null => listing.LoadError!,
        { Problems: [var problem, ..] } => $"Can't be played yet. {problem.Message}",
        var map => $"{HudText.Kilometres(map.Header.WidthPx * map.Definition.MetresPerPixel!.Value)} × {HudText.Kilometres(map.Header.HeightPx * map.Definition.MetresPerPixel!.Value)}, {HudText.Count(map.Fields.Fields.Count, "field")}",
    };
}
