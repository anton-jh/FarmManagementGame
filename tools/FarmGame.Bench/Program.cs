using FarmGame.Bench;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;

// Measures how fast the simulation is with few and many vehicles on the placeholder map, and how fast it is saved (docs/05, Speed).
//
//   dotnet run --project tools/FarmGame.Bench -c Release -- [--map <map.json>] [--config <file>]

var mapPath = new MapLibrary(MapLibrary.DefaultRootPath).DefinitionPath(new MapId(MapLibrary.PlaceholderFolderName));
var configPath = Path.Combine("src", "FarmGame.Client", "data", "prototype-farm.json");

for (var i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--map" when i + 1 < args.Length: mapPath = args[++i]; break;
        case "--config" when i + 1 < args.Length: configPath = args[++i]; break;
        default:
            Console.Error.WriteLine($"Unknown argument '{args[i]}', or its value is missing. Options: --map <map.json> --config <file>");
            return 1;
    }
}
foreach (var path in new[] { mapPath, configPath })
    if (!File.Exists(path))
    {
        Console.Error.WriteLine($"There is no file '{path}'. Run this from the repository root, with the placeholder map generated.");
        return 1;
    }

var file = MapLoader.Read(mapPath);
var map = CheckedMap.Check(file.Header);
var config = PrototypeConfig.Parse(File.ReadAllText(configPath), configPath);
var cases = new[] { new BusyFarm(1, 1), new BusyFarm(10, 1), new BusyFarm(10, 5), new BusyFarm(10, 2, 3), new BusyFarm(1, 2, HasSupport: true), new BusyFarm(10, 5, HasSupport: true), new BusyFarm(10, 5, HasSupport: true, HasChasers: true) };

// The first round only gets the code compiled.
foreach (var farm in cases) farm.Measure(map, config);
foreach (var farm in cases) Console.WriteLine(farm.Measure(map, config));
foreach (var farm in new[] { cases[0], cases[^1] }) Console.WriteLine(SaveTimes.Measure(file, farm.AtWork(map, config), farm.Enlarge(config)));
return 0;
