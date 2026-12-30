using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Editing;

/// <summary>
/// The map open in the editor: its edit history and selection, where it is saved, and what is worked out from the
/// current version. The map check runs in the background after each change, so its result may lag a frame or two.
/// </summary>
public sealed class EditorDocument
{
    private IReadOnlyList<MapItem> _selection = [];
    private MapDefinition _derivedFrom;
    private FieldLayer _fields;
    private RoadNetwork _roads;
    private Task<CheckedMap?>? _check;
    private MapDefinition? _checking;
    private MapDefinition? _checkFailedFor;

    private readonly Action<string, Exception> _logError;

    /// <param name="definitionPath">Where the map is saved.</param>
    /// <param name="logError">Logs a failure with its context. Called from a worker thread.</param>
    public EditorDocument(string definitionPath, CheckedMap map, Action<string, Exception> logError)
    {
        _logError = logError;
        DefinitionPath = definitionPath;
        Header = map.Header;
        History = new EditHistory(map.Definition);
        _derivedFrom = map.Definition;
        _fields = map.Fields;
        _roads = map.Definition.Roads();
        Checked = map;
    }

    /// <summary>Where the map is saved. Changes on save as.</summary>
    public string DefinitionPath { get; private set; }

    /// <summary>The map as it was opened or saved as, and its image size.</summary>
    public MapHeader Header { get; private set; }

    /// <summary>Starts again on save as: the new map's steps don't lead back to the old map's file.</summary>
    public EditHistory History { get; private set; }

    public MapDefinition Map => History.Current;

    public int WidthPx => Header.WidthPx;

    public int HeightPx => Header.HeightPx;

    /// <summary>The current map's fields, worked out.</summary>
    public FieldLayer Fields
    {
        get
        {
            Derive();
            return _fields;
        }
    }

    public RoadNetwork Roads
    {
        get
        {
            Derive();
            return _roads;
        }
    }

    /// <summary>The latest finished check. It may be of an earlier version while a newer one runs.</summary>
    public CheckedMap Checked { get; private set; }

    public bool IsChecking => _check is not null || (!ReferenceEquals(Checked.Definition, Map) && !CheckFailed);

    /// <summary>The check of the current map failed (it is logged); it is tried again after the next change.</summary>
    public bool CheckFailed => ReferenceEquals(_checkFailedFor, Map);

    /// <summary>Replaced, never changed, so a new list means a new selection.</summary>
    public IReadOnlyList<MapItem> Selection => _selection;

    /// <summary>Starts or collects the background check. Call once a frame.</summary>
    public void Update()
    {
        if (_check is { IsCompleted: true } done)
        {
            _check = null;
            if (done.Result is { } result) Checked = result;
            else _checkFailedFor = _checking;
        }
        if (_check is null && !ReferenceEquals(Checked.Definition, Map) && !CheckFailed)
        {
            var header = Header with { Definition = Map };
            var fields = Fields;
            _checking = Map;
            _check = Task.Run(() => Check(header, fields));
        }
    }

    /// <summary>Runs on a worker; a failure is logged there, so a check still running when the editor closes needs no one to wait for it.</summary>
    private CheckedMap? Check(MapHeader header, FieldLayer fields)
    {
        try
        {
            return CheckedMap.Check(header, fields);
        }
        catch (Exception ex)
        {
            _logError($"Checking map '{header.Definition.Name}' failed", ex);
            return null;
        }
    }

    /// <summary>Selects the items that are in the current map, each once.</summary>
    public void Select(IEnumerable<MapItem> items)
    {
        var selection = new List<MapItem>();
        foreach (var item in items)
            if (!selection.Contains(item) && item.ExistsIn(Map)) selection.Add(item);
        if (!selection.SequenceEqual(_selection)) _selection = selection;
    }

    /// <summary>Adds the item to the selection, or takes it out if it is already in.</summary>
    public void ToggleSelected(MapItem item)
    {
        Select(_selection.Contains(item) ? _selection.Where(i => i != item).ToList() : _selection.Append(item).ToList());
    }

    /// <summary>Makes the edit, or gives the reason it was refused.</summary>
    public string? Apply(EditResult result)
    {
        switch (result)
        {
            case Applied applied:
                if (applied.Map.Validate() is { } error)
                    throw new InvalidOperationException($"An edit made an invalid map: {error}");
                History.Apply(applied.Map);
                Select(applied.Select);
                return null;
            case Refusal refusal:
                return refusal.Reason;
            default:
                throw new ArgumentException($"Unknown edit result {result.GetType().Name}.", nameof(result));
        }
    }

    public void Undo()
    {
        var before = Map;
        History.Undo();
        Select(PointEdits.Carry(before, Map, _selection));
    }

    public void Redo()
    {
        var before = Map;
        History.Redo();
        Select(PointEdits.Carry(before, Map, _selection));
    }

    /// <summary>Saves the map where it is.</summary>
    /// <exception cref="IOException">The file couldn't be written; the saved map is unchanged.</exception>
    /// <exception cref="UnauthorizedAccessException">The file couldn't be written; the saved map is unchanged.</exception>
    public void Save()
    {
        var map = Map;
        map.SaveFile(DefinitionPath);
        History.MarkSaved();
    }

    /// <summary>
    /// The current version was saved as a new map (<paramref name="file"/>, read back from its files): goes on
    /// editing that one. Its fields are this version's, so their pixels carry over.
    /// </summary>
    public void SavedAs(MapFile file)
    {
        var header = file.Header;
        var saved = Map with { Name = header.Definition.Name, Image = header.Definition.Image, Heights = header.Definition.Heights };
        if (saved != header.Definition) throw new InvalidOperationException($"Map '{file.DefinitionPath}' doesn't read back as it was saved.");
        History = new EditHistory(saved);
        DefinitionPath = file.DefinitionPath;
        Header = header with { Definition = saved };
        Select(_selection);
    }

    /// <summary>The fields of a map shown while a tool works on it, reusing the current map's pixels where they match.</summary>
    public FieldLayer FieldsOf(MapDefinition preview) => Fields.WithFields(preview.Fields);

    public FieldPixels? Field(FieldId id) => Fields.Fields.FirstOrDefault(f => f.Field.Id == id);

    private void Derive()
    {
        if (ReferenceEquals(_derivedFrom, Map)) return;
        _fields = _fields.WithFields(Map.Fields);
        _roads = Map.Roads();
        _derivedFrom = Map;
    }
}
