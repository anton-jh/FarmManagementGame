using Godot;

namespace FarmGame.Client.Menus;

/// <summary>Opens the player's folders outside the game.</summary>
public static class MenuFolder
{
    /// <summary>A button that opens a folder, which is made if it isn't there.</summary>
    public static Button Button(string text, string path) => MenuPanel.Button(text, () =>
    {
        try
        {
            Directory.CreateDirectory(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushError($"The folder '{path}' couldn't be made: {ex}");
            return;
        }
        Show(path);
    });

    /// <summary>Opens a folder, or the folder a file is in with the file selected.</summary>
    public static void Show(string path)
    {
        var error = OS.ShellShowInFileManager(path);
        if (error != Error.Ok) GD.PushError($"'{path}' couldn't be shown: {error}.");
    }
}
