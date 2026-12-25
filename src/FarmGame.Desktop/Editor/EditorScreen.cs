using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Desktop.Camera;
using FarmGame.Desktop.Editor.Model;
using FarmGame.Desktop.Editor.Tools;
using FarmGame.Desktop.Errors;
using FarmGame.Desktop.Input;
using FarmGame.Desktop.Map;
using FarmGame.Desktop.Map.Overlays;
using FarmGame.Desktop.Screens;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Editor;

/// <summary>
/// The map editor: the map with its content, a toolbar on the left, the selection and problems on the right and
/// a status line at the bottom. Every change is one undo step. Keys are listed in the F1 help.
/// </summary>
public sealed class EditorScreen : IScreen, IToolHost
{
    private const int ToolbarWidthPx = 150;
    private const double MessageSeconds = 5;
    private const string SavingAsText = "Saving as a new map...";

    /// <summary>The status line's share of the bar along the bottom; the cursor position has the rest.</summary>
    private const float StatusWidthShare = 0.75f;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private readonly ScreenContext _context;
    private readonly EditorDocument _document;
    private readonly MapRenderer _renderer;
    private readonly MapOverlay _overlay;
    private readonly PixelMeshRenderer _meshRenderer;
    private readonly Camera2D _camera;
    private readonly CameraController _cameraController;
    private readonly UiRoot _ui;
    private readonly EditorPanel _panel;
    private readonly ToolCanvas _canvas;
    private readonly IEditorTool[] _tools;
    private readonly SelectTool _select = new();
    private readonly RoadTool _road = new();
    private readonly Dictionary<IEditorTool, Button> _toolButtons = [];
    private readonly Button _undo = new("Undo");
    private readonly Button _redo = new("Redo");
    private readonly Button _save = new("Save");
    private readonly Button _saveAs = new("Save as...");
    private readonly Button _menu = new("Close");
    private readonly Label _status;
    private readonly Label _cursorText;
    private readonly ToolInput _toolInput = new();
    private readonly EditorHelp _help;
    private readonly ItemDrawing _itemDrawing = new();

    private IEditorTool _tool;
    private Rectangle _mapArea;
    private Rectangle _statusArea;
    private double _time;
    private string? _message;
    private double _messageUntil;
    private bool _dimImagery;

    private MapDefinition _shownMap;
    private RoadNetwork _shownRoads;
    private PixelMesh[] _unreachable = [];
    private PanelState _panelShows;
    private (Vector2 World, SnapTargets Targets, PixelPoint? Ignore, MapDefinition Map, bool Free, double TolerancePx, Snap Snap)? _lastSnap;
    private PixelPoint? _cursorPixel;
    private Task<MapHeader?>? _savingAs;

    /// <summary>What the panel was last refreshed for; compared by reference, as maps compare by value.</summary>
    private readonly record struct PanelState(MapDefinition? Map, IReadOnlyList<MapItem>? Selection, CheckedMap? Checked, bool IsChecking, bool IsDirty, IEditorTool? Tool)
    {
        public bool Matches(PanelState other) =>
            ReferenceEquals(Map, other.Map) && ReferenceEquals(Selection, other.Selection) && ReferenceEquals(Checked, other.Checked)
            && IsChecking == other.IsChecking && IsDirty == other.IsDirty && ReferenceEquals(Tool, other.Tool);
    }

    /// <param name="renderer">Owned by this screen from here on.</param>
    /// <param name="startWithScale">Starts in the Scale tool, for a new map.</param>
    public EditorScreen(ScreenContext context, CheckedMap map, MapRenderer renderer, bool startWithScale = false)
    {
        _context = context;
        _document = new EditorDocument(map, context.Maps.Rules);
        _renderer = renderer;
        _overlay = new MapOverlay(context.Device, context.Ui);
        _meshRenderer = new PixelMeshRenderer(context.Device);
        _camera = new Camera2D(new Vector2(map.Header.WidthPx, map.Header.HeightPx), context.ViewportSizePx);
        _cameraController = new CameraController(_camera);
        _canvas = new ToolCanvas(context.Ui.Pixel);
        _help = new EditorHelp(context.Ui);

        var ui = context.Ui;
        _ui = new UiRoot(ui);
        _tools = [_select, new FieldTool(), new IslandTool(), new SplitTool(), _road, new EntranceTool(), new BoundaryTool(), new FarmyardTool(), new ScaleTool()];
        foreach (var tool in _tools)
        {
            var button = new Button($"{tool.Name}   {tool.Key}");
            button.Clicked += () => Choose(tool);
            _toolButtons[tool] = button;
            _ui.Add(button);
        }
        _undo.Clicked += Undo;
        _redo.Clicked += Redo;
        _save.Clicked += () => Save();
        _saveAs.Clicked += SaveAs;
        _menu.Clicked += Leave;
        foreach (var button in new[] { _undo, _redo, _save, _saveAs, _menu }) _ui.Add(button);

        _status = new Label(ui, "");
        _cursorText = new Label(ui, "") { Colour = UiStyle.MutedTextColour };
        _ui.Add(_status);
        _ui.Add(_cursorText);

        _panel = new EditorPanel(ui, _ui);
        _panel.JoinClicked += Join;
        _panel.DeleteClicked += DeleteSelection;
        _panel.Edited += Apply;
        _panel.ProblemChosen += ShowProblem;

        Show(_document.Map);
        _tool = _select;
        Choose(startWithScale ? _tools.First(t => t is ScaleTool) : _select);
    }

    public EditorDocument Document => _document;

    public MapRules Rules => _context.Maps.Rules;

    public double TolerancePx => EditorStyle.PickToleranceScreenPx / _camera.Zoom;

    public double DragThresholdPx => EditorStyle.DragThresholdScreenPx / _camera.Zoom;

    public void SetViewport(Point viewportSizePx)
    {
        var ui = _context.Ui;
        var row = ui.ControlHeightPx;
        _camera.SetViewport(viewportSizePx);

        var x = UiStyle.MarginPx;
        var y = UiStyle.MarginPx;
        foreach (var tool in _tools)
        {
            _toolButtons[tool].Bounds = new Rectangle(x, y, ToolbarWidthPx, row);
            y += row + UiStyle.SpacingPx;
        }
        Button[] commands = [_undo, _redo, _save, _saveAs, _menu];
        y = viewportSizePx.Y - UiStyle.MarginPx - commands.Length * (row + UiStyle.SpacingPx);
        foreach (var button in commands)
        {
            button.Bounds = new Rectangle(x, y, ToolbarWidthPx, row);
            y += row + UiStyle.SpacingPx;
        }

        var left = ToolbarWidthPx + UiStyle.MarginPx * 2;
        var right = viewportSizePx.X - EditorPanel.WidthPx;
        _statusArea = new Rectangle(left, viewportSizePx.Y - row, right - left, row);
        _status.Bounds = new Rectangle(left + UiStyle.PaddingPx, _statusArea.Y, (int)(_statusArea.Width * StatusWidthShare), row);
        _cursorText.Bounds = new Rectangle(_status.Bounds.Right, _statusArea.Y, _statusArea.Right - _status.Bounds.Right, row);
        _mapArea = new Rectangle(left, 0, right - left, viewportSizePx.Y - row);
        _panel.Layout(new Rectangle(right, 0, EditorPanel.WidthPx, viewportSizePx.Y));
        _ui.SetViewport(viewportSizePx);
    }

    public void Update(InputState input, float deltaSeconds, bool mouseActive)
    {
        _time += deltaSeconds;
        _document.Update();
        if (_savingAs is { IsCompleted: true } saved) SavedAs(saved);
        // While a save as copies the files, the map can be looked at but not changed.
        var busy = _savingAs is not null;
        if (!busy) _ui.Update(input, deltaSeconds, mouseActive);

        var overMap = mouseActive && !_ui.MouseOverUi && _mapArea.Contains(input.MousePosition);
        _cameraController.Update(input, deltaSeconds, overMap, keyboardActive: !_ui.CapturedKeyboard);
        if (busy)
        {
            RefreshStatus(overMap);
            return;
        }
        if (!_ui.CapturedKeyboard && HandleKeys(input)) return;

        var keys = !_ui.CapturedKeyboard;
        _toolInput.World = _camera.ScreenToWorld(input.MousePosition);
        _toolInput.OverMap = overMap;
        _toolInput.Pressed = overMap && input.LeftPressed;
        _toolInput.Down = input.LeftDown;
        _toolInput.Released = input.LeftReleased;
        _toolInput.Shift = input.Shift;
        _toolInput.Alt = input.Alt;
        _toolInput.Enter = keys && input.WasPressed(Keys.Enter);
        _toolInput.Backspace = keys && input.WasPressed(Keys.Back);
        _tool.Update(_toolInput, this);

        RefreshShownMap();
        RefreshPanel();
        RefreshStatus(overMap);
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        _renderer.Draw(spriteBatch, _camera);
        var ui = _context.Ui;
        if (_dimImagery)
        {
            spriteBatch.Begin();
            ui.Fill(spriteBatch, new Rectangle(0, 0, _camera.ViewportSizePx.X, _camera.ViewportSizePx.Y), EditorStyle.ImageryDimColour);
            spriteBatch.End();
        }
        _overlay.Draw(spriteBatch, _camera);
        if (_overlay.Visible) _meshRenderer.Draw(_camera, _unreachable);

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
        _canvas.Begin(spriteBatch, _camera);
        if (_overlay.Visible) DrawMarks(_shownMap, _shownRoads);
        _tool.Draw(_canvas);

        ui.DrawPanel(spriteBatch, new Rectangle(0, 0, _mapArea.X, _camera.ViewportSizePx.Y));
        ui.Fill(spriteBatch, new Rectangle(_mapArea.Right, 0, EditorPanel.WidthPx, _camera.ViewportSizePx.Y), UiStyle.SurfaceColour);
        ui.DrawPanel(spriteBatch, _statusArea);
        if (_help.Visible) _help.Draw(spriteBatch, new Vector2(_mapArea.X + UiStyle.MarginPx, UiStyle.MarginPx));
        spriteBatch.End();

        _ui.Draw(spriteBatch);
    }

    public void OnResumed()
    {
    }

    /// <summary>The window is being closed: with unsaved changes, ask first.</summary>
    public bool HoldQuit()
    {
        if (_savingAs is not null)
        {
            ShowMessage("Wait for the new map to be saved before quitting.");
            return true;
        }
        if (!_document.History.IsDirty) return false;
        ConfirmDiscard("Quit", _context.Screens.Quit);
        return true;
    }

    public void Dispose()
    {
        foreach (var mesh in _unreachable) mesh.Dispose();
        _meshRenderer.Dispose();
        _overlay.Dispose();
        _renderer.Dispose();
    }

    public Snap Snap(Vector2 world, SnapTargets targets, PixelPoint? ignore = null)
    {
        var free = _toolInput.Alt;
        var map = _document.Map;
        var tolerancePx = TolerancePx;
        if (_lastSnap is { } last && last.World == world && last.Targets == targets && last.Ignore == ignore && ReferenceEquals(last.Map, map)
            && last.Free == free && last.TolerancePx == tolerancePx)
            return last.Snap;
        var snap = free
            ? new Snap(new PixelPoint(Math.Clamp((int)MathF.Round(world.X), 0, _document.WidthPx), Math.Clamp((int)MathF.Round(world.Y), 0, _document.HeightPx)), SnapKind.None)
            : Snapping.Find(map, _document.Roads, world.X, world.Y, tolerancePx, targets, _document.WidthPx, _document.HeightPx, ignore);
        _lastSnap = (world, targets, ignore, map, free, tolerancePx, snap);
        return snap;
    }

    public void Apply(EditResult result)
    {
        if (_document.Apply(result) is { } reason) ShowMessage(reason);
    }

    public void ShowMessage(string message)
    {
        _message = message;
        _messageUntil = _time + MessageSeconds;
    }

    public void ShowDialog(Dialog dialog) => _ui.ShowDialog(dialog);

    /// <returns>The keys were for the screen, not the tool.</returns>
    private bool HandleKeys(InputState input)
    {
        if (input.Ctrl)
        {
            if (input.WasPressed(Keys.Z) && input.Shift || input.WasPressed(Keys.Y)) Redo();
            else if (input.WasPressed(Keys.Z)) Undo();
            else if (input.WasPressed(Keys.S) && input.Shift) SaveAs();
            else if (input.WasPressed(Keys.S)) Save();
            return false;
        }
        if (input.WasPressed(Keys.Escape))
        {
            if (_tool.Cancel()) return true;
            if (_document.Selection.Count > 0) _document.Select([]);
            else Leave();
            return true;
        }
        if (input.WasPressed(Keys.F1)) _help.Visible = !_help.Visible;
        if (input.WasPressed(Keys.Tab)) _overlay.Visible = !_overlay.Visible;
        if (input.WasPressed(Keys.O)) _dimImagery = !_dimImagery;
        if (input.WasPressed(Keys.Delete)) DeleteSelection();
        if (input.WasPressed(Keys.J)) Join();
        if (input.Alt) return false;
        foreach (var tool in _tools)
            if (input.WasPressed(tool.Key)) Choose(tool);
        return false;
    }

    private void Choose(IEditorTool tool)
    {
        if (tool.NeedsScale && _document.Map.MetresPerPixel is null)
        {
            ShowMessage($"Set the map's scale first, with the Scale tool ({Keys.K}).");
            return;
        }
        _tool.Cancel();
        _tool = tool;
        foreach (var (each, button) in _toolButtons) button.Checked = each == tool;
    }

    private void Undo()
    {
        _tool.Cancel();
        if (_document.History.CanUndo) _document.Undo();
        else ShowMessage("Nothing to undo.");
    }

    private void Redo()
    {
        _tool.Cancel();
        if (_document.History.CanRedo) _document.Redo();
        else ShowMessage("Nothing to redo.");
    }

    private void Join()
    {
        var fields = _document.Selection.OfType<FieldItem>().Select(f => f.Field).ToList();
        if (fields.Count < 2 || fields.Count != _document.Selection.Count)
        {
            ShowMessage("Select two or more fields to join (Shift+click).");
            return;
        }
        Apply(FieldEdits.Join(_document.Map, _document.Fields, fields));
    }

    private void DeleteSelection()
    {
        if (_document.Selection.Count == 0) return;
        _tool.Cancel();
        Apply(MapEdits.Delete(_document.Map, _document.Fields, _document.Selection));
    }

    /// <returns>The map was saved.</returns>
    private bool Save()
    {
        _ui.ClearFocus();
        try
        {
            _document.Save();
            ShowMessage("Saved.");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ErrorLog.Write($"Saving map to '{_document.Header.DefinitionPath}' failed", ex);
            _ui.ShowDialog(Dialog.Message("Couldn't save the map.", _document.Header.DefinitionPath));
            return false;
        }
    }

    private void SaveAs()
    {
        _ui.ClearFocus();
        _ui.ShowDialog(Dialog.Prompt("Save as a new map", "The new map gets its own folder with a copy of the image.", _document.Map.Name, "Save",
            ValidateName,
            name =>
            {
                var map = _document.Map with { Name = name.Trim() };
                var maps = _context.Maps;
                var imagePath = _document.Header.ImagePath;
                _tool.Cancel();
                _savingAs = Task.Run(() => CreateCopy(maps, map, imagePath));
            }));
    }

    /// <summary>Runs on a worker: makes the new map's folder and reads it back. A failure is logged and gives null.</summary>
    private static MapHeader? CreateCopy(MapLibrary maps, MapDefinition map, string imagePath)
    {
        try
        {
            return MapLoader.ReadHeader(maps.DefinitionPath(maps.Create(map, imagePath)));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or MapLoadException)
        {
            ErrorLog.Write($"Saving map '{map.Name}' as a new map failed", ex);
            return null;
        }
    }

    private void SavedAs(Task<MapHeader?> done)
    {
        _savingAs = null;
        if (done.Result is not { } header)
        {
            _ui.ShowDialog(Dialog.Message("Couldn't save the new map.", _context.Maps.RootPath));
            return;
        }
        _document.SavedAs(header);
        ShowMessage($"Saved as '{header.Definition.Name}'.");
    }

    internal static string? ValidateName(string name) => name.Trim().Length == 0 ? "Type a name." : null;

    private void Leave()
    {
        _ui.ClearFocus();
        if (!_document.History.IsDirty) _context.Screens.Pop();
        else ConfirmDiscard("Close", _context.Screens.Pop);
    }

    private void ConfirmDiscard(string verb, Action then)
    {
        _ui.ShowDialog(new Dialog(
            $"Save changes to '{_document.Map.Name}'?",
            $"{UnsavedSteps()} since the last save will be lost if you don't save.",
            new DialogButton("Cancel", null, DialogButtonRole.Cancel),
            new DialogButton($"{verb} without saving", then),
            new DialogButton("Save", () =>
            {
                if (Save()) then();
            }, DialogButtonRole.Default)));
    }

    private string UnsavedSteps() => _document.History.UnsavedSteps switch
    {
        1 => "1 change",
        var n when n > 0 => string.Create(Inv, $"{n} changes"),
        _ => "The changes",
    };

    /// <summary>Goes to the problem and spells it out in the status line, as the list may cut it short.</summary>
    private void ShowProblem(MapProblem problem)
    {
        ShowMessage(problem.Message);
        if (problem.Location is not { } at) return;
        _camera.Position = new Vector2(at.X, at.Y);
        _camera.Zoom = Math.Max(_camera.Zoom, Math.Min(Camera2D.MaxZoom, _camera.FitZoom * 4));
    }

    private void RefreshShownMap()
    {
        var shown = _tool.Preview ?? _document.Map;
        if (!ReferenceEquals(shown, _shownMap)) Show(shown);
        var unreachable = _document.Checked.Unreachable;
        if (_unreachable is not [var mesh] || !ReferenceEquals(mesh.Pixels, unreachable))
        {
            foreach (var old in _unreachable) old.Dispose();
            _unreachable = unreachable.IsEmpty ? [] : [new PixelMesh(_context.Device, unreachable, EditorStyle.UnreachableColour)];
        }
    }

    [MemberNotNull(nameof(_shownMap), nameof(_shownRoads))]
    private void Show(MapDefinition shown)
    {
        var current = ReferenceEquals(shown, _document.Map);
        _overlay.Update(shown, current ? _document.Fields : _document.FieldsOf(shown));
        _shownRoads = current ? _document.Roads : shown.Roads();
        _shownMap = shown;
    }

    private void RefreshPanel()
    {
        var shows = new PanelState(_document.Map, _document.Selection, _document.Checked, _document.IsChecking, _document.History.IsDirty, _tool);
        if (_panelShows.Matches(shows)) return;
        _panelShows = shows;
        _panel.Refresh(_document, _tool);
        _undo.Enabled = _document.History.CanUndo;
        _redo.Enabled = _document.History.CanRedo;
        _save.Text = _document.History.IsDirty ? "Save *" : "Save";
        var scaled = _document.Map.MetresPerPixel is not null;
        foreach (var (tool, button) in _toolButtons) button.Enabled = scaled || !tool.NeedsScale;
    }

    private void RefreshStatus(bool overMap)
    {
        var text = _savingAs is not null ? SavingAsText : _message is not null && _time < _messageUntil ? _message : _tool.Hint(this);
        if (!ReferenceEquals(text, _status.Text)) _status.Text = text;
        _status.Colour = ReferenceEquals(text, _message) ? UiStyle.WarningColour : UiStyle.TextColour;

        PixelPoint? pixel = overMap ? new PixelPoint((int)MathF.Floor(_toolInput.World.X), (int)MathF.Floor(_toolInput.World.Y)) : null;
        if (pixel == _cursorPixel) return;
        _cursorPixel = pixel;
        _cursorText.Text = pixel is { } p
            ? _document.Map.MetresPerPixel is { } mpp
                ? string.Create(Inv, $"{p.X}, {p.Y} px   {p.X * mpp:0} m, {p.Y * mpp:0} m")
                : string.Create(Inv, $"{p.X}, {p.Y} px")
            : "";
    }

    private void DrawMarks(MapDefinition map, RoadNetwork roads)
    {
        for (var i = 0; i < map.RoadNodes.Count; i++) _canvas.Square(map.RoadNodes[i].Position, EditorStyle.NodeSizePx, EditorStyle.NodeColour);

        var problems = _document.Checked.Problems;
        for (var i = 0; i < problems.Count; i++)
            if (problems[i].Location is { } at) _canvas.Handle(at, EditorStyle.ProblemMarkerSizePx, EditorStyle.ProblemColour);

        var selection = _document.Selection;
        var onlyOne = selection.Count == 1;
        for (var i = 0; i < selection.Count; i++)
            _itemDrawing.Draw(_canvas, map, roads, selection[i], EditorStyle.SelectionColour, EditorStyle.SelectionThicknessPx, handles: onlyOne);
        if (_tool == _select && _select.Hover is { } hover && !selection.Contains(hover.Item))
            _itemDrawing.Draw(_canvas, map, roads, hover.Item, EditorStyle.HoverColour, EditorStyle.DrawingThicknessPx, handles: false);
    }
}
