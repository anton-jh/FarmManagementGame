namespace FarmGame.Core.Maps;

/// <summary>One map in a <see cref="MapLibrary"/>, read and checked without decoding its image.</summary>
/// <param name="Map">Null when the map can't be read; <paramref name="LoadError"/> then says why.</param>
public sealed record MapListing(MapId Id, string DefinitionPath, CheckedMap? Map, string? LoadError)
{
    /// <summary>The map's name, or its folder name when the map can't be read.</summary>
    public string Name => Map?.Definition.Name ?? Id.FolderName;
}

/// <summary>The player's maps: one folder per map under <see cref="RootPath"/>, each holding a <c>map.json</c> and its image.</summary>
public sealed class MapLibrary(string rootPath, MapRules rules)
{
    public const string DefinitionFileName = "map.json";

    /// <summary>The per-user application data folder, e.g. <c>%LOCALAPPDATA%\FarmGame\Maps</c> on Windows.</summary>
    public static string DefaultRootPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "FarmGame", "Maps");

    public string RootPath { get; } = Path.GetFullPath(rootPath);

    /// <summary>The rules maps are checked against.</summary>
    public MapRules Rules { get; } = rules;

    public string FolderPath(MapId id) => Path.Combine(RootPath, id.FolderName);

    public string DefinitionPath(MapId id) => Path.Combine(FolderPath(id), DefinitionFileName);

    /// <summary>Every map folder, checked and sorted by map name. A folder without a <c>map.json</c> isn't a map and is skipped.</summary>
    /// <exception cref="IOException">The library folder itself can't be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The library folder itself can't be read.</exception>
    public IReadOnlyList<MapListing> List()
    {
        if (!Directory.Exists(RootPath)) return [];

        var listings = new List<MapListing>();
        foreach (var folder in Directory.EnumerateDirectories(RootPath))
        {
            var id = new MapId(Path.GetFileName(folder));
            var definitionPath = DefinitionPath(id);
            if (!File.Exists(definitionPath)) continue;

            try
            {
                listings.Add(new MapListing(id, definitionPath, CheckedMap.Check(MapLoader.ReadHeader(definitionPath), Rules), null));
            }
            catch (MapLoadException ex)
            {
                listings.Add(new MapListing(id, definitionPath, null, ex.Reason));
            }
        }

        listings.Sort((a, b) =>
        {
            var byName = StringComparer.CurrentCultureIgnoreCase.Compare(a.Name, b.Name);
            return byName != 0 ? byName : StringComparer.Ordinal.Compare(a.Id.FolderName, b.Id.FolderName);
        });
        return listings;
    }

    /// <summary>Deletes the map's folder and everything in it.</summary>
    /// <exception cref="IOException">The folder or a file in it couldn't be deleted.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder or a file in it couldn't be deleted.</exception>
    public void Delete(MapId id) => Directory.Delete(FolderPath(id), recursive: true);
}
