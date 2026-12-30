namespace FarmGame.Core.Files;

/// <summary>Where the game keeps the player's files.</summary>
public static class GameFolder
{
    /// <summary>The per-user application data folder, e.g. <c>%LOCALAPPDATA%\FarmGame</c> on Windows.</summary>
    public static string Path { get; } = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify),
        "FarmGame");
}
