using Godot;

namespace FarmGame.Client.Hud;

/// <summary>The part of a menu of orders about the jobs of a field: their timeline, and below it a column of buttons for each job.</summary>
public sealed partial class JobGridView : VBoxContainer
{
    private const int GapPx = HudTheme.Gap / 2;
    private const float ButtonPx = 50;
    private const float ColumnPx = ButtonPx + GapPx;

    private readonly List<OptionBox> _boxes = [];
    private readonly JobTimeline _timeline;

    /// <param name="colour">Of what the orders add.</param>
    public JobGridView(JobGrid jobs, Color colour)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        AddThemeConstantOverride("separation", GapPx);
        AddChild(_timeline = new JobTimeline(jobs.Columns, ButtonPx, GapPx, colour));
        foreach (var row in jobs.Rows)
        {
            var buttons = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            buttons.AddThemeConstantOverride("separation", GapPx);
            foreach (var option in row.Cells)
            {
                var box = OptionBox.Pictured(option, row.Action, colour);
                box.CustomMinimumSize = new Vector2(ButtonPx, 0);
                buttons.AddChild(box);
                _boxes.Add(box);
            }
            AddChild(buttons);
        }
        AddedRoomPx = jobs.MostAdded * ColumnPx;
    }

    /// <summary>All options, row by row.</summary>
    public IReadOnlyList<OptionBox> Boxes => _boxes;

    public JobPreview? Preview
    {
        set => _timeline.Preview = value;
    }

    /// <summary>How much room the timeline needs to the right of the grid when it shows new jobs.</summary>
    public float AddedRoomPx { get; }

    /// <summary>How far below the top the middle of the first row of buttons is. Only in the interface.</summary>
    public float FirstRowPx => _timeline.GetCombinedMinimumSize().Y + GapPx + _boxes[0].GetCombinedMinimumSize().Y / 2;
}
