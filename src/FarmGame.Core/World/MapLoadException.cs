namespace FarmGame.Core.World;

/// <summary>A map could not be loaded. <see cref="Reason"/> is plain words, fit to show the player.</summary>
public sealed class MapLoadException(string filePath, string reason, Exception? innerException = null)
    : Exception($"{filePath}: {reason}", innerException)
{
    public string FilePath { get; } = filePath;
    public string Reason { get; } = reason;
}
