namespace FarmGame.Core.Maps;

/// <summary>One map in a <see cref="MapLibrary"/>, read and checked without decoding its image.</summary>
/// <param name="Map">Null when the map can't be read; <paramref name="LoadError"/> then says why.</param>
public sealed record MapListing(MapId Id, string DefinitionPath, CheckedMap? Map, string? LoadError)
{
    /// <summary>The map's name, or its folder name when the map can't be read.</summary>
    public string Name => Map?.Definition.Name ?? Id.FolderName;
}

/// <summary>The player's maps: one folder per map under <see cref="RootPath"/>, each holding a <c>map.json</c> and its image.</summary>
public sealed class MapLibrary(string rootPath)
{
    public const string DefinitionFileName = "map.json";

    /// <summary>A new map's image is copied to this name plus the source's extension.</summary>
    public const string ImageFileStem = "map";

    /// <summary>A map's ground heights are kept under this name.</summary>
    public const string HeightsFileName = "heights.r16";

    /// <summary>The folder of the generated development map (tools/FarmGame.MapGen).</summary>
    public const string PlaceholderFolderName = "placeholder-3d";

    /// <summary>The per-user application data folder, e.g. <c>%LOCALAPPDATA%\FarmGame\Maps</c> on Windows.</summary>
    public static string DefaultRootPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "FarmGame", "Maps");

    public string RootPath { get; } = Path.GetFullPath(rootPath);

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
                listings.Add(new MapListing(id, definitionPath, CheckedMap.Check(MapLoader.ReadHeader(definitionPath)), null));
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

    /// <summary>
    /// Makes a new map: a folder named after the map, holding copies of the image and heights and the definition pointing at them.
    /// The folder keeps its name if the map is renamed later.
    /// </summary>
    /// <exception cref="IOException">The folder or its files couldn't be written; nothing is left behind.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder or its files couldn't be written; nothing is left behind.</exception>
    /// <param name="heightsSourcePath">The heights to copy; needed exactly when the definition has heights.</param>
    public MapId Create(MapDefinition definition, string imageSourcePath, string? heightsSourcePath = null)
    {
        if (definition.Heights is null != heightsSourcePath is null)
            throw new ArgumentException("The heights file must be given exactly when the map has heights.", nameof(heightsSourcePath));
        var id = FreeId(definition.Name);
        var folder = FolderPath(id);
        var imageName = ImageFileStem + Path.GetExtension(imageSourcePath).ToLowerInvariant();
        Directory.CreateDirectory(folder);
        try
        {
            MapFiles.WriteAtomically(Path.Combine(folder, imageName), temp => File.Copy(imageSourcePath, temp));
            if (heightsSourcePath is not null) MapFiles.WriteAtomically(Path.Combine(folder, HeightsFileName), temp => File.Copy(heightsSourcePath, temp));
            var heights = definition.Heights is { } source ? source with { File = HeightsFileName } : null;
            (definition with { Image = imageName, Heights = heights }).SaveFile(DefinitionPath(id));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
            {
                throw new IOException($"Making map folder '{folder}' failed, and the partly made folder couldn't be removed.", new AggregateException(ex, cleanup));
            }
            throw;
        }
        return id;
    }

    /// <summary>A folder name made from the map's name that no map uses yet.</summary>
    private MapId FreeId(string mapName)
    {
        var stem = new string(mapName.Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_').ToArray()).Trim();
        if (stem.Length == 0) stem = "map";
        for (var n = 1; ; n++)
        {
            var id = new MapId(n == 1 ? stem : $"{stem} {n}");
            if (!Directory.Exists(FolderPath(id))) return id;
        }
    }

    /// <summary>Deletes the map's folder and everything in it.</summary>
    /// <exception cref="IOException">The folder or a file in it couldn't be deleted.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder or a file in it couldn't be deleted.</exception>
    public void Delete(MapId id) => Directory.Delete(FolderPath(id), recursive: true);
}
