using FarmGame.Client.Dev;
using FarmGame.Client.Menus;
using FarmGame.Client.Saves;
using FarmGame.Core.Maps;
using FarmGame.Core.Saves;
using Godot;

namespace FarmGame.Client;

/// <summary>Goes between the main menu and the farm being played. Shows one of them at a time.</summary>
public sealed partial class Main : Node
{
    private const string ConfigPath = "res://data/prototype-farm.json";

    private readonly MapLibrary _maps = new(MapLibrary.DefaultRootPath);
    private readonly SaveLibrary _saves = new(SaveLibrary.DefaultRootPath);
    private DevOptions _options = DevOptions.None;
    private Node? _shown;

    public override void _Ready()
    {
        // A farm that isn't saved asks first.
        GetTree().AutoAcceptQuit = false;
        try
        {
            _options = DevOptions.Parse(OS.GetCmdlineUserArgs());
        }
        catch (Exception error) when (error is ArgumentException or FormatException)
        {
            GD.PushError(error.Message);
            GetTree().Quit(1);
            return;
        }
        if (_options == DevOptions.None) ShowMenu(null);
        else Load(_options.SavePath is { } save ? new SavedFarm(save, _saves.NameOfSaveAt(save)) : new NewFarm(_options.MapPath ?? _maps.DefinitionPath(new MapId(MapLibrary.PlaceholderFolderName))), _options);
    }

    public override void _Notification(int what)
    {
        if (what != NotificationWMCloseRequest) return;
        if (_shown is FarmView farm && !_options.QuitsByItself) farm.Menu.Quit();
        else GetTree().Quit();
    }

    private void ShowMenu(string? problem)
    {
        var menu = new MainMenu(_maps, _saves, problem);
        // The other options are for the first farm only.
        menu.Chosen += source => Load(source, DevOptions.None with { ConfigPath = _options.ConfigPath });
        menu.Quit += () => GetTree().Quit();
        Show(menu);
    }

    private void Load(FarmSource source, DevOptions options)
    {
        var configPath = options.ConfigPath ?? ConfigPath;
        var config = Godot.FileAccess.GetFileAsString(configPath);
        Show(new LoadingScreen(() => LoadedFarm.Load(source, config, configPath, options), farm => Play(farm, options), Fail));
    }

    private void Play(LoadedFarm farm, DevOptions options)
    {
        var start = Godot.Time.GetTicksMsec();
        var view = new FarmView(farm, _saves, options);
        view.Menu.Left += () => ShowMenu(null);
        view.Menu.HasQuit += () => GetTree().Quit();
        Show(view);
        GD.Print($"View built in {Godot.Time.GetTicksMsec() - start} ms");
    }

    private void Fail(string problem)
    {
        if (_options.QuitsByItself) GetTree().Quit(1);
        else ShowMenu(problem);
    }

    private void Show(Node next)
    {
        _shown?.QueueFree();
        _shown = next;
        AddChild(next);
    }
}
