using FarmGame.Client.Style;
using FarmGame.Client.Terrain;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Marks;

/// <summary>
/// Marks what the front window is about: the fields' outlines, and the path ahead of the vehicle. While an
/// overlay is on, it also shows the edges of every field.
/// </summary>
public sealed partial class MapMarks : Node3D
{
    /// <summary>The path of a working vehicle shows the rest of this swath, the turn and the next swath.</summary>
    private const int MoreSwaths = 1;

    /// <summary>A dash and its gap, as a share of the view's height.</summary>
    private const float DashShareOfView = 0.02f;

    private readonly ScreenLine _allFields;
    private readonly ScreenLine _outline;
    private readonly ScreenLine _path;
    private readonly List<VehiclePose> _poses = [];
    private readonly List<Vector2> _points = [];
    private readonly List<FieldPixels> _fields = [];
    private Activity? _activity;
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

    public void Show(IReadOnlyList<FieldPixels> fields, Vehicle? vehicle, long nowMs, float viewHeightMetres, bool overlayShows)
    {
        _allFields.Visible = overlayShows;
        if (!IsShown(fields)) ShowOutlines(fields);
        var activity = vehicle?.Activity is Driving or Working ? vehicle.Activity : null;
        if (!ReferenceEquals(activity, _activity) || (activity is not null && nowMs != _pathMs)) ShowPath(activity, nowMs);
        if (activity is not null) _path.Dash = viewHeightMetres * DashShareOfView;
    }

    private bool IsShown(IReadOnlyList<FieldPixels> fields)
    {
        if (fields.Count != _fields.Count) return false;
        for (var i = 0; i < fields.Count; i++)
            if (fields[i] != _fields[i]) return false;
        return true;
    }

    private void ShowOutlines(IReadOnlyList<FieldPixels> fields)
    {
        _fields.Clear();
        _fields.AddRange(fields);
        _outline.Clear();
        foreach (var field in fields) FieldOutline.AddTo(_outline, field.Field);
    }

    private void ShowPath(Activity? activity, long nowMs)
    {
        _activity = activity;
        _pathMs = nowMs;
        _path.Clear();
        _poses.Clear();
        _points.Clear();
        switch (activity)
        {
            case Driving driving:
                driving.Route.AddPathAhead(nowMs - driving.StartMs, _poses);
                break;
            case Working working:
                working.Pass.Plan.AddPathAhead(nowMs - working.StartMs, MoreSwaths, _poses);
                break;
            default:
                return;
        }
        foreach (var pose in _poses) _points.Add(new Vector2((float)pose.XPx, (float)pose.YPx));
        _path.Add(_points, closed: false);
    }
}
