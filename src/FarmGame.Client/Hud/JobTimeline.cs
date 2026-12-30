using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// The jobs of a field in the order they are done: one that waits starts where the one before ends, and one that follows
/// overlaps it on another lane. It shows the order, not how long jobs take. With a <see cref="Preview"/>, it also shows
/// what an option would do, and jobs move to where they would be.
/// </summary>
public sealed partial class JobTimeline : Control
{
    private const float LanePx = 16;
    private const float LaneGapPx = 2;

    /// <summary>Between what is in a job.</summary>
    private const float InnerGapPx = HudTheme.Gap / 2;

    /// <summary>Keeps jobs legible on any ground.</summary>
    private const float DarkEdgePx = 1;

    private const float EdgePx = 2;
    private const float MarkPx = 3;

    /// <summary>How much of a column a job that follows starts earlier.</summary>
    private const float OverlapShare = 0.45f;

    /// <summary>How fast a job moves to its place: in a second, the way left shrinks by e to the power of this.</summary>
    private const float MovePerSecond = 18;

    private readonly IReadOnlyList<JobColumn> _jobs;
    private readonly float _jobPx;
    private readonly float _gapPx;
    private readonly Color _colour;
    private readonly DashedBox _newBox;
    private readonly Rect2[] _places;

    /// <summary>Where the jobs are drawn, on their way to their places.</summary>
    private readonly Rect2[] _shown;

    private bool _isMoving;
    private JobPreview? _preview;
    private IReadOnlyList<Rect2> _added = [];

    /// <param name="jobPx">How wide a job is.</param>
    /// <param name="gapPx">Between two jobs.</param>
    /// <param name="colour">Of what the preview shows. New jobs can go past the right edge.</param>
    public JobTimeline(IReadOnlyList<JobColumn> jobs, float jobPx, float gapPx, Color colour)
    {
        (_jobs, _jobPx, _gapPx, _colour) = (jobs, jobPx, gapPx, colour);
        _newBox = new DashedBox { Fill = HudTheme.Surface, Edge = colour, EdgePx = EdgePx };
        _places = new Rect2[jobs.Count];
        Arrange();
        _shown = [.. _places];
        CustomMinimumSize = new Vector2(jobs.Count * (jobPx + gapPx) - gapPx, 2 * LanePx + LaneGapPx);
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
            var columnPx = _jobPx + _gapPx;
            var from = (places.Count - (follows ? OverlapShare : 0)) * columnPx;
            var place = new Rect2(from, lane * (LanePx + LaneGapPx), places.Count * columnPx + _jobPx - from, LanePx);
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
            case JobPreview.Added:
                foreach (var place in _added) DrawStyleBox(_newBox, place);
                break;
            case JobPreview.About about:
                DrawAbout(about, _shown[about.Column]);
                break;
        }
    }

    private void DrawJob(int i, Rect2 place)
    {
        var job = _jobs[i];
        DrawRect(place, HudTheme.DarkText);
        var inner = place.Grow(-DarkEdgePx);
        DrawRect(inner, job.IsStarted ? HudTheme.JobLeft : HudTheme.JobPlanned);
        if (job.IsStarted) DrawRect(inner with { Size = new Vector2(inner.Size.X * (float)job.WorkedShare, inner.Size.Y) }, HudTheme.JobDone);
        if (!job.HasVehicles) DrawRect(inner, HudTheme.Alert, filled: false, EdgePx);
        var text = job.IsStarted ? HudTheme.DarkText : HudTheme.Text;
        var x = place.Position.X + InnerGapPx;
        x += WriteNumber(i + 1, x, place, text) + InnerGapPx;
        foreach (var kind in job.Kinds)
        {
            if (x + MenuIcons.SmallSizePx > inner.End.X) break;
            DrawTexture(MenuIcons.SmallOf(MenuIcons.For(kind), this), new Vector2(x, place.Position.Y + (LanePx - MenuIcons.SmallSizePx) / 2), text);
            x += MenuIcons.SmallSizePx;
        }
    }

    /// <summary>Marks all of the job to work on it, its lower edge to support it, and its end to wait for it.</summary>
    private void DrawAbout(JobPreview.About about, Rect2 place)
    {
        switch (about.Role)
        {
            case JobRole.Work:
                DrawRect(place, _colour, filled: false, EdgePx);
                break;
            case JobRole.Support:
                DrawRect(new Rect2(place.Position.X, place.End.Y - MarkPx, place.Size.X, MarkPx), _colour);
                break;
            case JobRole.WaitFor:
                DrawRect(new Rect2(place.End.X - MarkPx, place.Position.Y, MarkPx, place.Size.Y), _colour);
                break;
        }
    }

    /// <returns>How wide it is.</returns>
    private float WriteNumber(int number, float x, Rect2 job, Color colour)
    {
        var (font, size, text) = (GetThemeFont("font", HudTheme.Muted), GetThemeFontSize("font_size", HudTheme.Muted), number.ToString());
        DrawString(font, new Vector2(x, job.Position.Y + (job.Size.Y + font.GetAscent(size) - font.GetDescent(size)) / 2), text, fontSize: size, modulate: colour);
        return font.GetStringSize(text, fontSize: size).X;
    }
}
