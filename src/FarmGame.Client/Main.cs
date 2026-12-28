using FarmGame.Client.Dev;
using FarmGame.Client.Hud;
using FarmGame.Client.Terrain;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client;

/// <summary>Starts the game: loads the map in the background, then shows the farm.</summary>
public sealed partial class Main : Node3D
{
    private const string ConfigPath = "res://data/prototype-farm.json";

    private sealed record Loaded(CheckedMap Map, HeightField Heights, byte[] FieldEdges, IReadOnlyList<PixelPoint> FieldMiddles, FarmSimulation Simulation);

    private readonly Label _message = new() { Theme = HudTheme.Create(), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private DevOptions _options = null!;
    private Task? _loading;
    private Loaded? _loaded;

    public override void _Ready()
    {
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
        _message.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_message);

        var path = _options.MapPath ?? new MapLibrary(MapLibrary.DefaultRootPath).DefinitionPath(new MapId(MapLibrary.PlaceholderFolderName));
        if (_options.MapPath is null && !File.Exists(path))
        {
            Fail("There is no placeholder map yet. Run tools/FarmGame.MapGen to make one (see the README).");
            return;
        }
        _message.Text = "Loading map…";
        var configPath = _options.ConfigPath ?? ConfigPath;
        var config = Godot.FileAccess.GetFileAsString(configPath);
        _loading = LoadInBackground(() => Load(path, config, configPath, _options));
    }

    public override void _Process(double delta)
    {
        if (_loading is not { IsCompleted: true } done) return;
        _loading = null;
        if (done.Exception?.InnerException is { } error)
        {
            GD.PushError(error.ToString());
            Fail(error is MapLoadException problem ? $"The map couldn't be opened. {problem.Reason}" : "The game couldn't start. The log has the details.");
            return;
        }
        _message.Visible = false;
        var (map, heights, fieldEdges, fieldMiddles, simulation) = _loaded!;
        var start = Godot.Time.GetTicksMsec();
        AddChild(new FarmView(map, heights, fieldEdges, fieldMiddles, simulation, _options));
        GD.Print($"Map loaded after {start} ms; view built in {Godot.Time.GetTicksMsec() - start} ms");
    }

    private async Task LoadInBackground(Func<Loaded> load) => _loaded = await Task.Run(load);

    private static Loaded Load(string path, string config, string configPath, DevOptions options)
    {
        var header = MapLoader.ReadHeader(path);
        var map = CheckedMap.Check(header);
        if (!map.IsPlayable) throw new MapLoadException(path, $"The map has problems: {map.Problems[0].Message}");
        var simulation = new FarmSimulation(map, PrototypeConfig.Parse(config, configPath));
        DevQueues.Fill(simulation, options.FillQueues);
        simulation.AdvanceTo((long)(options.Hours * 3_600_000));
        var edges = FieldEdges.Distances(map.Fields);
        return new Loaded(map, MapLoader.LoadHeights(header), edges, FieldEdges.Middles(map.Fields, edges), simulation);
    }

    private void Fail(string message)
    {
        _message.Text = message;
        if (_options.CapturePath is null && _options.BenchmarkSeconds <= 0) return;
        GD.PushError(message);
        GetTree().Quit(1);
    }
}
