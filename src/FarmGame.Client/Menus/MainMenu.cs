using FarmGame.Client.Hud;
using FarmGame.Client.Saves;
using FarmGame.Client.Style;
using FarmGame.Core.Maps;
using FarmGame.Core.Saves;
using Godot;

namespace FarmGame.Client.Menus;

/// <summary>What the game starts with: go on with a farm, start a new one or open a save.</summary>
public sealed partial class MainMenu : Control
{
    private readonly Button _continue;
    private readonly Label _latest = new() { ThemeTypeVariation = HudTheme.Muted, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly MenuPanel _start;
    private readonly NewFarmPage _newFarm;
    private readonly LoadFarmPage _loadFarm;

    /// <param name="problem">Why a farm couldn't be opened, if that is why the menu is shown.</param>
    public MainMenu(MapLibrary maps, SaveLibrary saves, string? problem)
    {
        Theme = HudTheme.Create();
        SetAnchorsPreset(LayoutPreset.FullRect);
        var background = new ColorRect { Color = Palette.Background };
        background.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(background);

        _continue = MenuPanel.Button("Continue", () => Choose(_loadFarm!.Latest!));
        _start = new MenuPanel("Farm Management Game",
            new Label { Text = problem ?? "", Visible = problem is not null, ThemeTypeVariation = HudTheme.Problem, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(420, 0) },
            _continue, _latest, MenuPanel.Button("New farm", () => Show(_newFarm!)), MenuPanel.Button("Load farm", () => Show(_loadFarm!)), MenuPanel.Button("Quit", () => Quit?.Invoke()));
        _newFarm = new NewFarmPage(maps, map => Chosen?.Invoke(new NewFarm(map)), () => Show(_start));
        _loadFarm = new LoadFarmPage(saves, Choose, () => Show(_start));
        _loadFarm.Listed += ShowLatest;
        foreach (var page in (ReadOnlySpan<Control>)[_start, _newFarm, _loadFarm]) AddChild(page);
        ShowLatest();
        Show(_start);
    }

    /// <summary>Raised with the farm to play.</summary>
    public event Action<FarmSource>? Chosen;

    public event Action? Quit;

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape } || _start.Visible) return;
        Show(_start);
        GetViewport().SetInputAsHandled();
    }

    private void Choose(SaveListing save) => Chosen?.Invoke(new SavedFarm(save.FilePath, save.Name));

    private void ShowLatest()
    {
        var latest = _loadFarm.Latest;
        _continue.Disabled = latest is null;
        _latest.Visible = latest is not null;
        if (latest is not null) _latest.Text = $"{latest.Title}, {HudText.LongDate(latest.Info!.FarmDate)}";
    }

    private void Show(Control page)
    {
        foreach (var other in (ReadOnlySpan<Control>)[_start, _newFarm, _loadFarm]) other.Visible = other == page;
    }
}
