using FarmGame.Core.Files;

namespace FarmGame.Core.Maps;

/// <summary>Identifies a map in a <see cref="MapLibrary"/>: the name of its folder.</summary>
public readonly record struct MapId
{
    public string FolderName { get; }

    public MapId(string folderName)
    {
        if (PortableFileName.ProblemWith(folderName) is { } problem) throw new ArgumentException($"'{folderName}' isn't a valid map folder name. {problem}", nameof(folderName));
        FolderName = folderName;
    }

    public override string ToString() => FolderName;
}
