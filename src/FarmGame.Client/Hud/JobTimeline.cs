using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// The jobs of a field in the order they are done: one that waits starts where the one before ends, and one that follows
/// overlaps it on another lane. It shows the order, not how long jobs take. With a <see cref="Preview"/>, it also shows
/// what an option would do, and jobs move to where they would be.
/// </summary>
public sealed partial class JobTimeline : Control
{
    private const float LanePx = 24;
    private const float LaneGapPx = 4;
    private const float LanesPx = 2 * LanePx + LaneGapPx;

    /// <summary>Below the lanes, for a vehicle that does something about a job there is.</summary>
    private const float VehiclePx = 24;

    private const float MarkPx = 3;
    private const float EdgePx = 2;

    /// <summary>How much of a column a job that follows starts earlier.</summary>
    private const float OverlapShare = 0.45f;

    /// <summary>How fast a job moves to its place: in a second, the way left shrinks by e to the power of this.</summary>
    private const float MovePerSecond = 18;

    private readonly IReadOnlyList<JobColumn> _jobs;
    private readonly float _columnPx;
    private readonly Color _colour;
    private readonly DashedBox _newBox;
    private readonly Rect2[] _places;

    /// <summary>Where the jobs are drawn, on their way to their places.</summary>
    private readonly Rect2[] _shown;

    private bool _isMoving;
    private JobPreview? _preview;
    private IReadOnlyList<Rect2> _added = [];

    /// <param name="columnPx">How wide a job is, with the gap behind it.</param>
    /// <param name="mostAdded">How many new jobs there has to be room for.</param>
    /// <param name="colour">Of what the preview shows.</param>
    public JobTimeline(IReadOnlyList<JobColumn> jobs, float columnPx, int mostAdded, Color colour)
    {
        (_jobs, _columnPx, _colour) = (jobs, columnPx, colour);
        _newBox = new DashedBox { Fill = HudTheme.Surface, Edge = colour, EdgePx = EdgePx };
        _places = new Rect2[jobs.Count];
        Arrange();
        _shown = [.. _places];
        CustomMinimumSize = new Vector2(columnPx * (jobs.Count + mostAdded), LanesPx + VehiclePx);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public JobPreview? Preview
    {
        set
        {
            _preview = value;
            Arrange();
            QueueRedraw();
        }
    }

    /// <summary>Finds the places of all jobs, with the new ones among them.</summary>
    private void Arrange()
    {
        var added = _preview as JobPreview.Added;
        var places = new List<Rect2>();
        var lane = 0;
        _added = [];
        for (var i = 0; i <= _jobs.Count; i++)
        {
            if (added?.Place == i) _added = added.Follows.Select(Next).ToList();
            if (i < _jobs.Count && added is not { ReplacesAll: true }) _places[i] = Next(_jobs[i].Follows);
        }
        _isMoving = true;

        Rect2 Next(bool follows)
        {
            follows &= places.Count > 0;
            lane = follows ? 1 - lane : 0;
            var from = (places.Count - (follows ? OverlapShare : 0)) * _columnPx;
            var place = new Rect2(from, lane * (LanePx + LaneGapPx), (places.Count + 1) * _columnPx - HudTheme.Gap - from, LanePx);
            places.Add(place);
            return place;
        }
    }

    public override void _Process(double delta)
    {
        if (!_isMoving) return;
        _isMoving = false;
        var share = 1 - MathF.Exp(-MovePerSecond * (float)delta);
        for (var i = 0; i < _shown.Length; i++)
        {
            var (from, to) = (_shown[i], _places[i]);
            // Less than half a pixel can't be seen.
            var isThere = from.Position.DistanceTo(to.Position) < 0.5f && from.Size.DistanceTo(to.Size) < 0.5f;
            _shown[i] = isThere ? to : new Rect2(from.Position.Lerp(to.Position, share), from.Size.Lerp(to.Size, share));
            _isMoving |= !isThere;
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_preview is not JobPreview.Added { ReplacesAll: true })
            for (var i = 0; i < _jobs.Count; i++) DrawJob(i, _shown[i]);
        switch (_preview)
        {
            case JobPreview.Added added:
                foreach (var place in _added)
                {
                    DrawStyleBox(_newBox, place);
                    Write(added.Who, place.Position.X + HudTheme.Gap, place.Position.Y, LanePx, _colour, place.Size.X - 2 * HudTheme.Gap);
                }
                break;
            case JobPreview.About about:
                DrawAbout(about, _shown[about.Column]);
                break;
        }
    }

    private void DrawJob(int i, Rect2 place)
    {
        var job = _jobs[i];
        DrawRect(place, job.IsStarted ? HudTheme.JobLeft : HudTheme.JobPlanned);
        if (job.IsStarted) DrawRect(place with { Size = new Vector2(place.Size.X * (float)job.WorkedShare, place.Size.Y) }, HudTheme.JobDone);
        if (job.Vehicles.Count == 0) DrawRect(place, HudTheme.Alert, filled: false, EdgePx);
        var text = job.IsStarted ? HudTheme.DarkText : HudTheme.Text;
        var x = place.Position.X + HudTheme.Gap;
        x += Write((i + 1).ToString(), x, place.Position.Y, LanePx, text) + HudTheme.Gap;
        foreach (var kind in job.Kinds)
        {
            if (x + MenuIcons.SizePx > place.End.X) break;
            DrawTexture(MenuIcons.Of(MenuIcons.For(kind), this), new Vector2(x, place.Position.Y + (LanePx - MenuIcons.SizePx) / 2), text);
            x += MenuIcons.SizePx;
        }
    }

    /// <summary>Marks the job, or its end for a wait, and names the vehicle below it.</summary>
    private void DrawAbout(JobPreview.About about, Rect2 place)
    {
        var x = place.Position.X;
        switch (about.Role)
        {
            case JobRole.Work:
                DrawRect(place, _colour, filled: false, MarkPx);
                break;
            case JobRole.Support:
                DrawRect(new Rect2(x, place.End.Y + EdgePx, place.Size.X, MarkPx), _colour);
                break;
            case JobRole.WaitFor:
                DrawRect(new Rect2(place.End.X, place.Position.Y, MarkPx, LanesPx + VehiclePx - place.Position.Y), _colour);
                x = place.End.X + MarkPx + HudTheme.Gap;
                break;
        }
        Write(about.Role == JobRole.Work ? $"+ {about.Who}" : about.Who, x, LanesPx, VehiclePx, _colour);
    }

    /// <returns>How wide it is.</returns>
    /// <param name="mostPx">What doesn't fit is cut off. -1 for as wide as it needs.</param>
    private float Write(string text, float x, float top, float height, Color colour, float mostPx = -1)
    {
        var (font, size) = (GetThemeFont("font", HudTheme.Muted), GetThemeFontSize("font_size", HudTheme.Muted));
        DrawString(font, new Vector2(x, top + (height + font.GetAscent(size) - font.GetDescent(size)) / 2), text, HorizontalAlignment.Left, mostPx, size, colour);
        return font.GetStringSize(text, fontSize: size).X;
    }
}
