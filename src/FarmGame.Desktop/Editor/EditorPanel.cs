using System.Globalization;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;
using FarmGame.Desktop.Editor.Model;
using FarmGame.Desktop.Editor.Tools;
using FarmGame.Desktop.Ui;
using Microsoft.Xna.Framework;

namespace FarmGame.Desktop.Editor;

/// <summary>
/// The editor's side panel: what is selected (or the map, with nothing selected) as label and value pairs, one
/// editable name or width, Join and Delete, and the map's problems. Choosing a problem shows where it is.
/// </summary>
public sealed class EditorPanel
{
    public const int WidthPx = 320;

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private readonly UiStyle _ui;
    private readonly Label _title;
    private readonly PropertyList _properties;
    private readonly Label _caption;
    private readonly TextField _text;
    private readonly Button _join = new("Join (J)");
    private readonly Button _delete = new("Delete (Del)");
    private readonly Label _problemsTitle;
    private readonly ListView _problems;
    private Func<string, EditResult?>? _commit;
    private string _shownText = "";
    private IReadOnlyList<MapProblem> _shownProblems = [];
    private bool _refreshing;
    private Rectangle _area;

    public EditorPanel(UiStyle ui, UiRoot root)
    {
        _ui = ui;
        _title = new Label(ui, "");
        _properties = new PropertyList(ui);
        _caption = new Label(ui, "") { Colour = UiStyle.MutedTextColour };
        _text = new TextField(ui);
        _problemsTitle = new Label(ui, "");
        _problems = new ListView(ui, [new ListColumn("Problem", 1f)]) { EmptyText = "None: the map can be played." };

        _text.Committed += text =>
        {
            if (_commit?.Invoke(text) is not { } edit) return;
            // A refused change leaves nothing new to show, so the field goes back to what it showed.
            if (edit is Refusal) _text.Text = _shownText;
            Edited?.Invoke(edit);
        };
        _join.Clicked += () => JoinClicked?.Invoke();
        _delete.Clicked += () => DeleteClicked?.Invoke();
        _problems.SelectionChanged += () =>
        {
            if (!_refreshing && _problems.SelectedIndex >= 0) ProblemChosen?.Invoke(_shownProblems[_problems.SelectedIndex]);
        };

        foreach (var control in new Control[] { _title, _properties, _caption, _text, _join, _delete, _problemsTitle, _problems }) root.Add(control);
    }

    public event Action? JoinClicked;
    public event Action? DeleteClicked;

    /// <summary>The name or width field was changed; the result may be a refusal.</summary>
    public event Action<EditResult>? Edited;

    public event Action<MapProblem>? ProblemChosen;

    public Rectangle Area => _area;

    public void Layout(Rectangle area)
    {
        _area = area;
        var row = _ui.ControlHeightPx;
        var x = area.X + UiStyle.PaddingPx;
        var width = area.Width - UiStyle.PaddingPx * 2;
        var y = area.Y + UiStyle.PaddingPx;

        _title.Bounds = new Rectangle(x, y, width, row);
        y += row;
        _properties.Bounds = new Rectangle(x, y, width, _properties.HeightFor(_properties.RowCount));
        y = _properties.Bounds.Bottom;
        if (_text.Visible)
        {
            _caption.Bounds = new Rectangle(x, y, width, row);
            y += row;
            _text.Bounds = new Rectangle(x, y, width, row);
            y += row + UiStyle.SpacingPx;
        }
        var half = (width - UiStyle.SpacingPx) / 2;
        _join.Bounds = new Rectangle(x, y, half, row);
        _delete.Bounds = new Rectangle(x + half + UiStyle.SpacingPx, y, width - half - UiStyle.SpacingPx, row);
        y += row + UiStyle.PaddingPx * 2;

        _problemsTitle.Bounds = new Rectangle(x, y, width, row);
        y += row;
        _problems.Bounds = new Rectangle(x, y, width, Math.Max(row * 2, area.Bottom - UiStyle.PaddingPx - y));
    }

    /// <summary>Shows the document's selection and problems. Call when either, the map or the tool changes.</summary>
    public void Refresh(EditorDocument document, IEditorTool tool)
    {
        var map = document.Map;
        var selection = document.Selection;
        _commit = null;
        string? caption = null;
        string textValue = "";

        if (tool is RoadTool road)
        {
            Show("Road tool", []);
            caption = "Width of new roads (m)";
            textValue = NumberText.Format(road.WidthMetres);
            _commit = text =>
            {
                if (NumberText.TryParsePositive(text, out var width)) road.WidthMetres = width;
                _text.Text = NumberText.Format(road.WidthMetres);
                return null;
            };
        }
        else switch (selection)
        {
            case []:
                Show("Map", MapRows(document));
                caption = "Name";
                textValue = map.Name;
                _commit = text => MapEdits.Rename(document.Map, text);
                break;
            case [FieldItem only]:
                var field = map.Fields.First(f => f.Id == only.Field);
                Show("Field", FieldRows(document, field));
                caption = "Name";
                textValue = field.Name;
                _commit = text => FieldEdits.Rename(document.Map, only.Field, text);
                break;
            case [FarmyardItem only]:
                var farmyard = map.Farmyards.First(y => y.Id == only.Farmyard);
                Show("Farmyard", [("Junction", document.Roads.Node(farmyard.Node).Position.ToString())]);
                caption = "Name";
                textValue = farmyard.Name;
                _commit = text => FarmyardEdits.Rename(document.Map, only.Farmyard, text);
                break;
            case var items when items.All(i => i is RoadSegmentItem):
                var ids = items.Cast<RoadSegmentItem>().Select(i => i.Segment).ToList();
                var segments = map.RoadSegments.Where(s => ids.Contains(s.Id)).ToList();
                Show(segments.Count == 1 ? "Road" : $"{segments.Count} roads", [("Length", LengthText(document, segments.Sum(s => SegmentLengthPx(document.Roads, s))))]);
                caption = "Width (m)";
                textValue = segments.Select(s => s.WidthMetres).Distinct().Count() == 1 ? NumberText.Format(segments[0].WidthMetres) : "";
                _commit = text => NumberText.TryParsePositive(text, out var width)
                    ? RoadEdits.SetWidth(document.Map, ids, width)
                    : EditResult.Refused("Type a width in metres, such as 4 or 5.5.");
                break;
            case var items when items.All(i => i is FieldItem):
                var fields = items.Cast<FieldItem>().Select(i => document.Field(i.Field)!).ToList();
                Show($"{fields.Count} fields", [("Area", AreaText(document, fields.Sum(f => f.Pixels.PixelCount)))]);
                break;
            case [RoadNodeItem node]:
                Show("Road junction", [("Roads", document.Roads.SegmentsAtNode(node.Node).Count.ToString(Inv)), ("Position", document.Roads.Node(node.Node).Position.ToString())]);
                break;
            case [EntranceItem only]:
                Show("Entrance", EntranceRows(document, map.Entrances.First(e => e.Id == only.Entrance)));
                break;
            case [BoundaryItem only]:
                var boundary = map.Boundaries.First(b => b.Id == only.Boundary);
                Show("Boundary", [("Points", boundary.Points.Count.ToString(Inv)), ("Length", LengthText(document, PolylineLengthPx(boundary.Points)))]);
                break;
            case var items when items.All(i => i is CornerItem or BoundaryPointItem):
                var positions = items.Select(i => PointEdits.PositionOf(map, i)).OfType<PixelPoint>().Distinct().ToList();
                Show(positions.Count == 1 ? "Corner" : $"{positions.Count} corners", positions.Count == 1 ? [("Position", positions[0].ToString())] : []);
                break;
            default:
                Show($"{selection.Count} items", []);
                break;
        }

        _text.Visible = _caption.Visible = caption is not null;
        _caption.Text = caption ?? "";
        _shownText = textValue;
        if (!_text.IsFocused) _text.Text = textValue;
        _join.Enabled = selection.Count >= 2 && selection.All(i => i is FieldItem);
        _delete.Enabled = selection.Count > 0;

        RefreshProblems(document);
        Layout(_area);
    }

    private void Show(string title, IReadOnlyList<(string, string)> rows)
    {
        _title.Text = title;
        _properties.SetRows(rows);
    }

    private void RefreshProblems(EditorDocument document)
    {
        var problems = document.Checked.Problems;
        var count = problems.Count == 1 ? "1 problem" : $"{problems.Count} problems";
        _problemsTitle.Text = document.IsChecking ? $"{count} (checking...)" : document.CheckFailed ? $"{count} (couldn't check the last change)" : count;
        _problemsTitle.Colour = problems.Count > 0 ? UiStyle.WarningColour : UiStyle.TextColour;
        if (ReferenceEquals(problems, _shownProblems)) return;

        _refreshing = true;
        _shownProblems = problems;
        _problems.SetRows(problems.Select(p => new ListRow([new ListCell(p.Message, Warning: true)])).ToList());
        _problems.Select(-1);
        _refreshing = false;
    }

    private static List<(string, string)> MapRows(EditorDocument document)
    {
        var map = document.Map;
        var rows = new List<(string, string)> { ("Image", $"{document.WidthPx} × {document.HeightPx} px") };
        if (map.MetresPerPixel is { } mpp)
        {
            rows.Add(("Scale", $"{NumberText.Format(mpp, 4)} m per pixel"));
            rows.Add(("Ground", string.Create(Inv, $"{document.WidthPx * mpp / 1000:0.0#} × {document.HeightPx * mpp / 1000:0.0#} km")));
        }
        else
        {
            rows.Add(("Scale", "Not set"));
        }
        rows.Add(("Fields", map.Fields.Count.ToString(Inv)));
        rows.Add(("Field area", AreaText(document, document.Fields.Fields.Sum(f => f.Pixels.PixelCount))));
        rows.Add(("Farmyards", map.Farmyards.Count.ToString(Inv)));
        return rows;
    }

    private static List<(string, string)> FieldRows(EditorDocument document, Field field) =>
    [
        ("Area", AreaText(document, document.Field(field.Id)!.Pixels.PixelCount)),
        ("Parts", field.Parts.Count.ToString(Inv)),
        ("Islands", field.Parts.Sum(p => p.Islands.Count).ToString(Inv)),
        ("Entrances", document.Map.Entrances.Count(e => e.Field == field.Id).ToString(Inv)),
    ];

    private static List<(string, string)> EntranceRows(EditorDocument document, Entrance entrance)
    {
        var field = document.Map.Fields.FirstOrDefault(f => f.Id == entrance.Field)?.Name ?? entrance.Field.ToString();
        return entrance switch
        {
            SectionEntrance section => [("Field", field), ("Kind", "Along the road"), ("Length", string.Create(Inv, $"{section.EndMetres - section.StartMetres:0} m"))],
            _ => [("Field", field), ("Kind", "At a junction")],
        };
    }

    private static string AreaText(EditorDocument document, long pixels) =>
        document.Map.MetresPerPixel is { } mpp
            ? string.Create(Inv, $"{pixels * mpp * mpp / 10_000:N2} ha")
            : string.Create(Inv, $"{pixels:N0} pixels");

    private static string LengthText(EditorDocument document, double lengthPx) =>
        document.Map.MetresPerPixel is { } mpp ? string.Create(Inv, $"{lengthPx * mpp:N0} m") : string.Create(Inv, $"{lengthPx:N0} px");

    private static double SegmentLengthPx(RoadNetwork roads, RoadSegment segment) =>
        PolylineLengthPx([roads.Node(segment.From).Position, roads.Node(segment.To).Position]);

    private static double PolylineLengthPx(IReadOnlyList<PixelPoint> points)
    {
        var length = 0.0;
        for (var i = 1; i < points.Count; i++)
        {
            double dx = points[i].X - points[i - 1].X, dy = points[i].Y - points[i - 1].Y;
            length += Math.Sqrt(dx * dx + dy * dy);
        }
        return length;
    }
}
