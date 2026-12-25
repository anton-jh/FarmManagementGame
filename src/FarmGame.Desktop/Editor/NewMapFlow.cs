using FarmGame.Core.Maps;
using FarmGame.Desktop.Errors;
using FarmGame.Desktop.Map;
using FarmGame.Desktop.Screens;
using FarmGame.Desktop.Ui;
using NativeFileDialogs.Net;

namespace FarmGame.Desktop.Editor;

/// <summary>
/// Makes a new map from an image the player picks: asks for a name, copies the image into a new map folder in the
/// background, then opens the map in the editor with the Scale tool.
/// </summary>
public sealed class NewMapFlow(ScreenContext context, UiRoot ui)
{
    private static readonly Dictionary<string, string> ImageFilter = new() { ["Images"] = "png,jpg,jpeg,bmp" };

    private Task<MapId>? _creating;
    private string _creatingName = "";

    /// <summary>The image is being copied; the menu should wait.</summary>
    public bool IsBusy => _creating is not null;

    /// <summary>Shows the file dialog. The game waits while it is open, as the system dialog is modal.</summary>
    public void Start()
    {
        if (IsBusy) return;
        string path;
        try
        {
            if (Nfd.OpenDialog(out var picked, ImageFilter, null) != NfdStatus.Ok || picked is null) return;
            path = picked;
        }
        catch (NfdException ex)
        {
            ErrorLog.Write("Opening the file dialog failed", ex);
            ui.ShowDialog(Dialog.Message("Couldn't open the file dialog.", "Put the image in a map folder by hand instead (see the README)."));
            return;
        }

        try
        {
            RasterImage.ReadSize(path);
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write($"Reading image '{path}' failed", ex);
            ui.ShowDialog(Dialog.Message("Couldn't use that image.", ex is InvalidDataException ? ex.Message : path));
            return;
        }

        ui.ShowDialog(Dialog.Prompt("New map", $"Name the map made from {Path.GetFileName(path)}.", Path.GetFileNameWithoutExtension(path), "Create",
            EditorScreen.ValidateName, name => Create(name.Trim(), path)));
    }

    /// <summary>Collects the copy once it is done and opens the map. Call once a frame.</summary>
    public void Update()
    {
        if (_creating is not { IsCompleted: true } done) return;
        _creating = null;
        if (!done.IsCompletedSuccessfully)
        {
            ErrorLog.Write($"Making map '{_creatingName}' failed", done.Exception!);
            ui.ShowDialog(Dialog.Message("Couldn't make the map.", context.Maps.RootPath));
            return;
        }

        var id = done.Result;
        var listing = new MapListing(id, context.Maps.DefinitionPath(id), null, null);
        context.Screens.Push(new MapLoadingScreen(context, listing, playableOnly: false,
            (map, renderer) => new EditorScreen(context, map, renderer, startWithScale: true),
            reason => ui.ShowDialog(Dialog.Message("Couldn't open the new map.", reason))));
    }

    private void Create(string name, string imagePath)
    {
        _creatingName = name;
        var definition = new MapDefinition { Name = name, Image = MapLibrary.ImageFileStem };
        var maps = context.Maps;
        _creating = Task.Run(() => maps.Create(definition, imagePath));
    }
}
