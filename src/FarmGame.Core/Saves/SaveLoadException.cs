namespace FarmGame.Core.Saves;

/// <summary>A save could not be opened. <see cref="Reason"/> is plain words, fit to show the player.</summary>
public sealed class SaveLoadException(string filePath, string reason, Exception? innerException = null)
    : Exception($"{filePath}: {reason}", innerException)
{
    public string FilePath { get; } = filePath;
    public string Reason { get; } = reason;
}
