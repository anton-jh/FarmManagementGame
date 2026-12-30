using FarmGame.Client.Hud;
using FarmGame.Client.Saves;
using FarmGame.Core.Saves;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Menus;

/// <summary>The menu over a farm, for saving and leaving it. The game stands still while it is open.</summary>
public sealed partial class GameMenu : CanvasLayer
{
    private readonly FarmSimulation _simulation;
    private readonly SaveLibrary _library;
    private readonly FarmSaver _saver;

    /// <summary>Holds everything in the menu, dialogs too, as it has the theme.</summary>
    private readonly Control _root = new() { Theme = HudTheme.Create() };

    private readonly MenuPanel _start;
    private readonly SaveNamePage _namePage;
    private readonly Label _status = new() { ThemeTypeVariation = HudTheme.Muted, AutowrapMode = TextServer.AutowrapMode.WordSmart };
    private readonly Button _save;
    private readonly Button _saveAs;

    /// <summary>What to do once the farm is saved, if anything.</summary>
    private Action? _afterSave;

    public GameMenu(FarmSimulation simulation, SaveLibrary library, FarmSaver saver)
    {
        (_simulation, _library, _saver) = (simulation, library, saver);
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;

        _root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_root);
        // Also keeps clicks from what is below.
        var shade = new ColorRect { Color = HudTheme.Shade };
        shade.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(shade);

        _save = MenuPanel.Button("Save", Save);
        _saveAs = MenuPanel.Button("Save as…", AskForName);
        _start = new MenuPanel(simulation.World.Name, _status,
            MenuPanel.Button("Resume (Esc)", Close), _save, _saveAs, MenuPanel.Button("Main menu", LeaveToMainMenu), MenuPanel.Button("Quit", Quit));
        _namePage = new SaveNamePage(SaveAs, Back);
        _root.AddChild(_start);
        _root.AddChild(_namePage);
        saver.Finished += OnSaved;
        ShowStart();
    }

    /// <summary>Raised when the player goes back to the main menu.</summary>
    public event Action? Left;

    /// <summary>Raised when the player quits the game.</summary>
    public event Action? HasQuit;

    private bool IsAsking => _root.GetChildren().OfType<AcceptDialog>().Any(d => d.Visible);

    public void Open()
    {
        if (Visible) return;
        ShowStatus(null);
        ShowStart();
        Visible = true;
        GetTree().Paused = true;
    }

    /// <summary>Quits the game, once the player has said what to do with what isn't saved.</summary>
    public void Quit() => Leave("quit", () => HasQuit?.Invoke());

    public override void _ExitTree() => GetTree().Paused = false;

    public override void _Process(double delta)
    {
        _save.Disabled = _saveAs.Disabled = _saver.IsSaving;
        if (_saver.IsSaving) _status.Text = $"Saving… {HudText.Percent(_saver.Progress)}";
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (!Visible || @event is not InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Escape }) return;
        if (_namePage.Visible) Back();
        else Close();
        GetViewport().SetInputAsHandled();
    }

    private void LeaveToMainMenu() => Leave("leave", () => Left?.Invoke());

    private void Close()
    {
        _afterSave = null;
        Visible = false;
        GetTree().Paused = false;
    }

    private void Back()
    {
        _afterSave = null;
        ShowStart();
    }

    private void Save()
    {
        if (_saver.SavedAs is { } name) _saver.Save(name);
        else AskForName();
    }

    private void AskForName()
    {
        _start.Visible = false;
        _namePage.Visible = true;
        _namePage.Suggest(_saver.SavedAs?.Text ?? (SaveName.ProblemWith(_simulation.World.Name) is null ? _simulation.World.Name : "Farm"));
    }

    private void SaveAs(SaveName name)
    {
        if (IsAsking || _saver.IsSaving) return;
        bool isTaken;
        try
        {
            isTaken = _saver.SavedAs != name && _library.Has(name);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushError($"The saves in '{_library.RootPath}' couldn't be read: {ex}");
            OnSaved("The saves folder couldn't be read.");
            return;
        }
        if (isTaken) HudDialog.Confirm(_root, $"Replace the save '{name}'?", [Describe(name)], "Replace", Start);
        else Start();

        void Start()
        {
            ShowStart();
            _saver.Save(name);
        }
    }

    private string Describe(SaveName name)
    {
        try
        {
            return $"The farm on {HudText.Describe(SaveReader.ReadInfo(_library.PathOf(name)))}";
        }
        catch (SaveLoadException ex)
        {
            GD.PushWarning(ex.ToString());
            return "The file, which can't be opened";
        }
    }

    private void Leave(string verb, Action leave)
    {
        if (IsAsking) return;
        Open();
        if (_saver.IsSaving) _afterSave = () => Leave(verb, leave);
        else if (!_saver.HasUnsavedProgress) leave();
        else
            HudDialog.Ask(_root, $"Save the farm before you {verb}?",
                [new DialogList("Lost without saving:", [_saver.SavedDate is { } date ? $"Everything since {HudText.DateTime(date)}" : "The whole farm. It has never been saved"])],
                [
                    new DialogChoice("Save", default, () =>
                    {
                        _afterSave = leave;
                        Save();
                    }),
                    new DialogChoice("Don't save", KeyModifierMask.MaskCtrl, leave),
                ]);
    }

    private void OnSaved(string? problem)
    {
        var next = _afterSave;
        _afterSave = null;
        if (problem is null && next is not null)
        {
            next();
            return;
        }
        // The player has to know, also after closing the menu.
        if (problem is not null) Open();
        ShowStart();
        ShowStatus(problem);
    }

    private void ShowStart() => (_start.Visible, _namePage.Visible) = (true, false);

    private void ShowStatus(string? problem)
    {
        _status.ThemeTypeVariation = problem is null ? HudTheme.Muted : HudTheme.Problem;
        _status.Text = problem ?? (_saver.SavedAs is not { } name ? "Not saved yet" : _saver.HasUnsavedProgress ? $"Save: {name}, from {HudText.DateTime(_saver.SavedDate!.Value)}" : $"Saved as {name}");
    }
}
