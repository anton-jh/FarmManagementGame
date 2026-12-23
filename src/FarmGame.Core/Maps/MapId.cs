namespace FarmGame.Core.Maps;

/// <summary>Identifies a map in a <see cref="MapLibrary"/>: the name of its folder.</summary>
public readonly record struct MapId
{
    public string FolderName { get; }

    public MapId(string folderName)
    {
        if (string.IsNullOrWhiteSpace(folderName) || folderName is "." or ".." ||
            folderName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            folderName.Contains('/') || folderName.Contains('\\'))
            throw new ArgumentException($"'{folderName}' isn't a valid map folder name.", nameof(folderName));
        FolderName = folderName;
    }

    public override string ToString() => FolderName;
}
