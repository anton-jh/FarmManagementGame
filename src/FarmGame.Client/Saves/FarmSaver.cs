using FarmGame.Core.Saves;
using Godot;

namespace FarmGame.Client.Saves;

/// <summary>Saves the farm being played in the background, one save at a time, and knows what isn't saved yet.</summary>
public sealed partial class FarmSaver : Node, IProgress<double>
{
    private readonly OpenFarm _farm;
    private readonly SaveLibrary _library;
    private readonly bool _isFromSave;
    private Moment _saved;
    private (SaveName Name, Moment Moment, Task Writing)? _saving;
    private double _progress;

    /// <param name="name">The save the farm was opened from, if it was.</param>
    /// <param name="isFromSave">Whether the farm as it is now is in a file.</param>
    public FarmSaver(OpenFarm farm, SaveLibrary library, SaveName? name, bool isFromSave)
    {
        (_farm, _library, SavedAs, _isFromSave) = (farm, library, name, isFromSave);
        _saved = Now;
        // The menu pauses the game, but saving goes on.
        ProcessMode = ProcessModeEnum.Always;
    }

    /// <summary>The state changes only with time or with the player's commands.</summary>
    private readonly record struct Moment(long Ms, int Commands);

    /// <summary>Raised when a save is done, with what went wrong in plain words if it failed.</summary>
    public event Action<string?>? Finished;

    /// <summary>The save the farm goes to, or null if it has none yet.</summary>
    public SaveName? SavedAs { get; private set; }

    public bool IsSaving => _saving is not null;

    /// <summary>How much of the save under way is written, from 0 to 1.</summary>
    public double Progress => Volatile.Read(ref _progress);

    public bool HasUnsavedProgress => _saved != Now;

    /// <summary>The farm's date when it was last saved, or null if it never was.</summary>
    public DateTime? SavedDate => SavedAs is not null || _isFromSave ? _farm.Simulation.DateAt(_saved.Ms) : null;

    private Moment Now => new(_farm.Simulation.NowMs, _farm.Simulation.Commands.Count);

    /// <summary>Saves the farm as it is now. It then belongs to that save.</summary>
    public void Save(SaveName name)
    {
        if (IsSaving) throw new InvalidOperationException("The farm is already being saved.");
        Volatile.Write(ref _progress, 0);
        // Captured here, while nothing changes the simulation.
        var captured = _farm.Capture();
        var savedAt = DateTime.UtcNow;
        _saving = (name, Now, Task.Run(() => _library.Save(name, captured, savedAt, this)));
    }

    public override void _Process(double delta)
    {
        if (_saving is not { Writing.IsCompleted: true } done) return;
        _saving = null;
        if (done.Writing.IsCompletedSuccessfully)
        {
            (SavedAs, _saved) = (done.Name, done.Moment);
            Finished?.Invoke(null);
            return;
        }
        GD.PushError($"Saving '{done.Name}' failed: {done.Writing.Exception}");
        Finished?.Invoke("The farm couldn't be saved. Is there room on the disk, and can the saves folder be written to?");
    }

    void IProgress<double>.Report(double value) => Volatile.Write(ref _progress, value);
}
