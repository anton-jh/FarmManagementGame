using Godot;

namespace FarmGame.Client.Hud;

/// <summary>The part of a menu of orders about the jobs of a field: their timeline, and below it a column of options for each job.</summary>
public sealed partial class JobGridView : PanelContainer
{
    private const float RowNamePx = 64;
    private const float MostColumnPx = 100;

    /// <summary>With many jobs, columns get as narrow as their buttons can be.</summary>
    private const float LeastColumnPx = 64;

    private readonly List<OptionBox> _boxes = [];
    private readonly VBoxContainer _content = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly Control? _head;
    private readonly JobTimeline? _timeline;

    /// <param name="timing">When the orders take effect.</param>
    /// <param name="widthPx">How much room there is.</param>
    public JobGridView(JobGrid jobs, OrderTiming timing, float widthPx, MenuCaption caption)
    {
        ThemeTypeVariation = HudTheme.PanelOf(timing);
        MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_content);
        var colour = OrderMark.Colour(timing);
        var columnPx = Math.Clamp((widthPx - RowNamePx - 5 * HudTheme.Gap) / (jobs.Columns.Count + jobs.MostAdded), LeastColumnPx, MostColumnPx);
        var cellPx = columnPx - HudTheme.Gap;
        if (jobs.Columns.Count > 0)
        {
            var head = NewRow();
            head.AddChild(new Control { CustomMinimumSize = new Vector2(RowNamePx, 0), MouseFilter = MouseFilterEnum.Ignore });
            var above = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            above.AddChild(_timeline = new JobTimeline(jobs.Columns, columnPx, jobs.MostAdded, colour));
            var names = NewRow();
            for (var i = 0; i < jobs.Columns.Count; i++) names.AddChild(NameOf(jobs.Columns[i], i + 1, cellPx));
            above.AddChild(names);
            head.AddChild(above);
            _content.AddChild(_head = head);
        }
        foreach (var row in jobs.Rows)
        {
            var cells = NewRow();
            cells.AddChild(new Label { Text = NameOf(row.Action), CustomMinimumSize = new Vector2(RowNamePx, 0) });
            foreach (var option in row.Cells)
            {
                var box = new OptionBox(option, new JobGlyph(row.Action, colour)) { CustomMinimumSize = new Vector2(cellPx, 0) };
                cells.AddChild(box);
                _boxes.Add(box);
            }
            _content.AddChild(cells);
        }
        _content.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Ignore });
        _content.AddChild(caption);
    }

    /// <summary>All options, row by row.</summary>
    public IReadOnlyList<OptionBox> Boxes => _boxes;

    public JobPreview? Preview
    {
        set
        {
            if (_timeline is not null) _timeline.Preview = value;
        }
    }

    /// <summary>How far below the top the middle of the first row of options is. Only in the interface.</summary>
    public float FirstRowPx =>
        GetThemeStylebox("panel").GetMargin(Side.Top) + (_head is null ? 0 : _head.GetCombinedMinimumSize().Y + HudTheme.Gap) + _boxes[0].GetCombinedMinimumSize().Y / 2;

    private static HBoxContainer NewRow() => new() { MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>The job's number, and who has it.</summary>
    private static VBoxContainer NameOf(JobColumn job, int number, float widthPx)
    {
        var name = new VBoxContainer { CustomMinimumSize = new Vector2(widthPx, 0), MouseFilter = MouseFilterEnum.Ignore };
        name.AddThemeConstantOverride("separation", 0);
        name.AddChild(new Label { Text = $"Job {number}", ThemeTypeVariation = HudTheme.Heading, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis });
        name.AddChild(new Label
        {
            Text = job.Vehicles.Count == 0 ? "Nobody" : string.Join(", ", job.Vehicles),
            ThemeTypeVariation = job.Vehicles.Count == 0 ? HudTheme.Problem : HudTheme.Muted,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        });
        return name;
    }

    private static string NameOf(JobAction action) => action switch
    {
        JobAction.New => "New job",
        JobAction.Join => "Join",
        JobAction.Follow => "Follow",
        JobAction.After => "After",
        JobAction.Support => "Support",
        JobAction.WaitFor => "Wait for",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
    };
}
