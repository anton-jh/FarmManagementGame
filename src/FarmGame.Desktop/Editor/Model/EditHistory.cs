using FarmGame.Core.Maps;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>The map being edited, with undo and redo. Each applied map is one step; the selection isn't part of it.</summary>
public sealed class EditHistory(MapDefinition initial)
{
    /// <summary>Steps kept for undo. Each step is a whole map, but it shares every list an edit didn't touch with the step before.</summary>
    public const int MaxUndoSteps = 500;

    private readonly List<MapDefinition> _undo = [];
    private readonly List<MapDefinition> _redo = [];
    private MapDefinition _saved = initial;

    public MapDefinition Current { get; private set; } = initial;

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    /// <summary>The map differs from the version last saved (an undo back to it counts as no change).</summary>
    public bool IsDirty => !ReferenceEquals(Current, _saved);

    /// <summary>Makes <paramref name="next"/> the current map as one undoable step; a map equal to the current one is ignored.</summary>
    public void Apply(MapDefinition next)
    {
        if (next == Current) return;
        _undo.Add(Current);
        if (_undo.Count > MaxUndoSteps) _undo.RemoveAt(0);
        _redo.Clear();
        Current = next;
    }

    /// <summary>Undo or redo steps between the current map and the saved one; null if the saved map is no longer among them.</summary>
    public int? UnsavedSteps
    {
        get
        {
            if (!IsDirty) return 0;
            for (var i = _undo.Count - 1; i >= 0; i--)
                if (ReferenceEquals(_undo[i], _saved)) return _undo.Count - i;
            for (var i = _redo.Count - 1; i >= 0; i--)
                if (ReferenceEquals(_redo[i], _saved)) return _redo.Count - i;
            return null;
        }
    }

    public void Undo()
    {
        if (!CanUndo) return;
        _redo.Add(Current);
        Current = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
    }

    public void Redo()
    {
        if (!CanRedo) return;
        _undo.Add(Current);
        Current = _redo[^1];
        _redo.RemoveAt(_redo.Count - 1);
    }

    public void MarkSaved() => _saved = Current;
}
