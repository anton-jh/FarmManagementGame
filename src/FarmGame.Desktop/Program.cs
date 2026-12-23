using FarmGame.Desktop;

// Usage: FarmGame [--map <path to map.json>]
// Default: the placeholder map copied next to the executable.
var mapPath = Path.Combine(AppContext.BaseDirectory, "maps", "placeholder", "map.json");
for (var i = 0; i < args.Length; i++)
{
    if (args[i] == "--map" && i + 1 < args.Length) mapPath = args[++i];
}

using var game = new FarmGameApp(mapPath);
game.Run();
