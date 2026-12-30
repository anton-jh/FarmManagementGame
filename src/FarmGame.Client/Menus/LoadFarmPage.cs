using FarmGame.Client.Hud;
using FarmGame.Core.Saves;
using Godot;

namespace FarmGame.Client.Menus;

/// <summary>The player's saves, the latest first, to open or delete.</summary>
public sealed partial class LoadFarmPage : Control
{
    private readonly SaveLibrary _library;
    private readonly Action<SaveListing> _chosen;
    private readonly MenuList _list = new();
    private Task<IReadOnlyList<SaveListing>>? _reading;

    public LoadFarmPage(SaveLibrary library, Action<SaveListing> chosen, Action back)
    {
        (_library, _chosen) = (library, chosen);
        SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(new MenuPanel("Load farm", _list, MenuFolder.Button("Show saves folder", library.RootPath), MenuPanel.Button("Back (Esc)", back)));
        VisibilityChanged += () =>
        {
            if (Visible) Read();
        };
        Read();
    }

    /// <summary>Raised when the saves have been read.</summary>
    public event Action? Listed;

    /// <summary>The save to go on with, or null if there is none that can be opened or they haven't been read yet.</summary>
    public SaveListing? Latest { get; private set; }

    public override void _Process(double delta)
    {
        if (_reading is not { IsCompleted: true } done) return;
        _reading = null;
        if (!done.IsCompletedSuccessfully)
        {
            GD.PushError($"The saves in '{_library.RootPath}' couldn't be read: {done.Exception}");
            _list.Say("The saves folder couldn't be read.");
        }
        else ShowSaves(done.Result);
        Latest = done.IsCompletedSuccessfully ? done.Result.FirstOrDefault(s => s.Info is not null) : null;
        Listed?.Invoke();
    }

    private void Read()
    {
        if (_reading is not null) return;
        _list.Say("Looking for saves…");
        _reading = Task.Run(_library.List);
    }

    private void ShowSaves(IReadOnlyList<SaveListing> saves)
    {
        if (saves.Count == 0)
        {
            _list.Say("There are no saves yet.");
            return;
        }
        _list.Clear();
        foreach (var save in saves)
            _list.Add(save.Title, save.Info is { } info ? HudText.Describe(info) : save.LoadError!,
                new RowAction("Open", () => _chosen(save), save.Info is not null),
                new RowAction("Show file", () => MenuFolder.Show(save.FilePath)),
                new RowAction("Delete", () => AskToDelete(save)));
    }

    private void AskToDelete(SaveListing save) =>
        HudDialog.Confirm(this, $"Delete the save '{save.Title}'?", [save.Info is { } info ? $"The farm on {HudText.Describe(info)}" : "The file, which can't be opened"], "Delete", () =>
        {
            try
            {
                _library.Delete(save);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                GD.PushError($"'{save.FilePath}' couldn't be deleted: {ex}");
                _list.Say($"The save '{save.Title}' couldn't be deleted. Is it open in another program?");
                return;
            }
            Read();
        });
}
