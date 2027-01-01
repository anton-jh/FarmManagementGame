using FarmGame.Client.Dev;
using FarmGame.Client.Terrain;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Saves;
using FarmGame.Core.Simulation;

namespace FarmGame.Client.Saves;

/// <summary>Where a farm to play comes from.</summary>
public abstract record FarmSource;

/// <param name="MapPath">The map's <c>map.json</c>.</param>
public sealed record NewFarm(string MapPath) : FarmSource;

/// <param name="Name">Null if the file isn't one of the player's saves.</param>
public sealed record SavedFarm(string Path, SaveName? Name) : FarmSource;

/// <summary>A farm ready to be shown, with what is worked out from its map for that.</summary>
public sealed record LoadedFarm(OpenFarm Farm, FarmSource Source, byte[] FieldEdges, byte[] BareGround, IReadOnlyList<PixelPoint> FieldMiddles)
{
    /// <summary>Takes a while.</summary>
    /// <param name="config">The game's rules, as JSON.</param>
    /// <param name="configPath">Named in errors.</param>
    /// <exception cref="MapLoadException">A new farm's map can't be played.</exception>
    /// <exception cref="SaveLoadException">The save can't be opened.</exception>
    public static LoadedFarm Load(FarmSource source, string config, string configPath, DevOptions options)
    {
        var rules = PrototypeConfig.Parse(config, configPath);
        var farm = source switch
        {
            NewFarm start => Start(start.MapPath, rules),
            SavedFarm saved => SaveReader.Open(saved.Path, rules),
            _ => throw new ArgumentOutOfRangeException(nameof(source), source, null),
        };
        DevQueues.Fill(farm.Simulation, options.FillQueues);
        farm.Simulation.AdvanceTo(farm.Simulation.NowMs + (long)(options.Hours * 3_600_000));
        var edges = Terrain.FieldEdges.Distances(farm.Map.Fields);
        var world = farm.Simulation.World;
        var bare = Terrain.BareGround.Mark(farm.Map, world.WidthPx, world.HeightPx, world.MetresPerPixel);
        return new LoadedFarm(farm, source, edges, bare, Terrain.FieldEdges.Middles(farm.Map.Fields, edges));
    }

    private static OpenFarm Start(string mapPath, PrototypeConfig rules)
    {
        var file = MapLoader.Read(mapPath);
        var map = CheckedMap.Check(file.Header);
        if (!map.IsPlayable) throw new MapLoadException(mapPath, $"The map has problems: {map.Problems[0].Message}");
        return new OpenFarm(map, MapLoader.LoadHeights(file), new FarmSimulation(map, rules));
    }
}
