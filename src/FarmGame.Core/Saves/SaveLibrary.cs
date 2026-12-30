using FarmGame.Core.Files;

namespace FarmGame.Core.Saves;

/// <summary>One save in a <see cref="SaveLibrary"/>, read without opening it.</summary>
/// <param name="Name">Null when the file has a name that doesn't work on every computer. Then it can't be opened.</param>
/// <param name="Info">Null when the save can't be opened; <paramref name="LoadError"/> then says why.</param>
public sealed record SaveListing(string FilePath, SaveName? Name, SaveInfo? Info, string? LoadError)
{
    public string Title => Name?.Text ?? Path.GetFileNameWithoutExtension(FilePath);
}

/// <summary>The player's saves: one file per save under <see cref="RootPath"/>, named after the save.</summary>
public sealed class SaveLibrary(string rootPath)
{
    public const string Extension = ".farm";

    /// <summary>The per-user application data folder, e.g. <c>%LOCALAPPDATA%\FarmGame\Saves</c> on Windows.</summary>
    public static string DefaultRootPath { get; } = Path.Combine(GameFolder.Path, "Saves");

    public string RootPath { get; } = Path.GetFullPath(rootPath);

    /// <summary>Every save, the latest first. Ones that can't be opened come last.</summary>
    /// <exception cref="IOException">The folder can't be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder can't be read.</exception>
    public IReadOnlyList<SaveListing> List() =>
        [.. Files().Select(ReadListing).OrderByDescending(s => s.Info?.SavedAt ?? DateTime.MinValue).ThenBy(s => s.FilePath, StringComparer.Ordinal)];

    /// <summary>The file a save is in or would be in.</summary>
    /// <exception cref="IOException">The folder can't be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder can't be read.</exception>
    public string PathOf(SaveName name) => Files().FirstOrDefault(f => NameOf(f) == name) ?? Path.Combine(RootPath, name.Text + Extension);

    /// <exception cref="IOException">The folder can't be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder can't be read.</exception>
    public bool Has(SaveName name) => File.Exists(PathOf(name));

    /// <summary>The save a file is, or null if it isn't one of these saves.</summary>
    public SaveName? NameOfSaveAt(string path) =>
        string.Equals(Path.GetDirectoryName(Path.GetFullPath(path)), RootPath, StringComparison.OrdinalIgnoreCase) && IsSave(path) ? NameOf(path) : null;

    /// <summary>Saves a farm, in place of the save of that name if there is one.</summary>
    /// <param name="progress">Gets how much is written, from 0 to 1.</param>
    /// <exception cref="IOException">The save couldn't be written. One that was there is unchanged.</exception>
    /// <exception cref="UnauthorizedAccessException">The save couldn't be written. One that was there is unchanged.</exception>
    public void Save(SaveName name, CapturedFarm farm, DateTime savedAtUtc, IProgress<double>? progress = null, CancellationToken cancellation = default)
    {
        Directory.CreateDirectory(RootPath);
        SaveWriter.Write(PathOf(name), farm, savedAtUtc, progress, cancellation);
    }

    /// <exception cref="IOException">The file couldn't be deleted.</exception>
    /// <exception cref="UnauthorizedAccessException">The file couldn't be deleted.</exception>
    public void Delete(SaveListing save) => File.Delete(save.FilePath);

    private IEnumerable<string> Files() => Directory.Exists(RootPath) ? Directory.EnumerateFiles(RootPath).Where(IsSave).Order(StringComparer.Ordinal) : [];

    private static bool IsSave(string path) => string.Equals(Path.GetExtension(path), Extension, StringComparison.OrdinalIgnoreCase);

    private static SaveName? NameOf(string path) => Path.GetFileNameWithoutExtension(path) is var text && SaveName.ProblemWith(text) is null ? new SaveName(text) : null;

    private static SaveListing ReadListing(string path)
    {
        if (NameOf(path) is not { } name) return new SaveListing(path, null, null, $"The file has to be renamed. {SaveName.ProblemWith(Path.GetFileNameWithoutExtension(path))}");
        try
        {
            return new SaveListing(path, name, SaveReader.ReadInfo(path), null);
        }
        catch (SaveLoadException ex)
        {
            return new SaveListing(path, name, null, ex.Reason);
        }
    }
}
