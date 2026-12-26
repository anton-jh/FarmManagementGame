using FarmGame.Client.Style;
using FarmGame.Client.Terrain;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Marks;

/// <summary>
/// Marks what the front window is about: the field's outline, and the path ahead of the machine working it. While an
/// overlay is on, it also shows the edges of every field.
/// </summary>
public sealed partial class MapMarks : Node3D
{
    /// <summary>The path shows the rest of this swath, the turn and the next swath.</summary>
    private const int MoreSwaths = 1;

    /// <summary>A dash and its gap, as a share of the view's height.</summary>
    private const float DashShareOfView = 0.02f;

    private readonly ScreenLine _allFields;
    private readonly ScreenLine _outline;
    private readonly ScreenLine _path;
    private readonly List<MachinePose> _poses = [];
    private readonly List<Vector2> _points = [];
    private FieldPixels? _field;
    private Job? _job;
    private long _pathMs = -1;

    public MapMarks(MapSurface surface, FieldLayer fields)
    {
        _allFields = new ScreenLine(surface, Palette.OverlayFieldEdge, 1.5f, onOverlay: true);
        foreach (var field in fields.Fields) FieldOutline.AddTo(_allFields, field.Field);
        AddChild(_allFields);
        _outline = new ScreenLine(surface, Palette.FieldOutline, 3);
        _path = new ScreenLine(surface, Palette.PathAhead, 3);
        AddChild(_outline);
        AddChild(_path);
    }

    public void Show(FieldPixels? field, Job? job, long nowMs, float viewHeightMetres, bool overlayShows)
    {
        _allFields.Visible = overlayShows;
        if (field != _field) ShowOutline(field);
        if (job != _job || (job is not null && nowMs != _pathMs)) ShowPath(job, nowMs);
        if (job is not null) _path.Dash = viewHeightMetres * DashShareOfView;
    }

    private void ShowOutline(FieldPixels? field)
    {
        _field = field;
        _outline.Clear();
        if (field is not null) FieldOutline.AddTo(_outline, field.Field);
    }

    private void ShowPath(Job? job, long nowMs)
    {
        _job = job;
        _pathMs = nowMs;
        _path.Clear();
        if (job is null) return;
        _poses.Clear();
        _points.Clear();
        job.Plan.AddPathAhead(nowMs - job.StartMs, MoreSwaths, _poses);
        foreach (var pose in _poses) _points.Add(new Vector2((float)pose.XPx, (float)pose.YPx));
        _path.Add(_points, closed: false);
    }
}
