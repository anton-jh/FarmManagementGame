using FarmGame.Client.Style;
using FarmGame.Client.Terrain;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Marks;

/// <summary>
/// Marks the selected vehicle's path ahead, to where it drives or to the end of the strip it has claimed, and the
/// outlines of the fields it has work on and of the one the front window is about. While an overlay is on, it also shows
/// the edges of every field.
/// </summary>
public sealed partial class MapMarks : Node3D
{
    /// <summary>A dash and its gap, as a share of the view's height.</summary>
    private const float DashShareOfView = 0.02f;

    private readonly FarmSimulation _simulation;
    private readonly ScreenLine _allFields;
    private readonly ScreenLine _outline;
    private readonly ScreenLine _path;
    private readonly List<VehiclePose> _poses = [];
    private readonly List<Vector2> _points = [];
    private readonly List<FieldPixels> _wanted = [];
    private readonly List<FieldPixels> _fields = [];
    private Activity? _activity;
    private long _pathMs = -1;

    public MapMarks(FarmSimulation simulation, MapSurface surface, FieldLayer fields)
    {
        _simulation = simulation;
        _allFields = new ScreenLine(surface, Palette.OverlayFieldEdge, 1.5f, onOverlay: true);
        foreach (var field in fields.Fields) FieldOutline.AddTo(_allFields, field.Field);
        AddChild(_allFields);
        _outline = new ScreenLine(surface, Palette.FieldOutline, 3);
        _path = new ScreenLine(surface, Palette.PathAhead, 3);
        AddChild(_outline);
        AddChild(_path);
    }

    /// <param name="field">The field the front window is about, if any.</param>
    /// <param name="vehicle">The selected vehicle, if any.</param>
    public void Show(FieldPixels? field, Vehicle? vehicle, long nowMs, float viewHeightMetres, bool overlayShows)
    {
        _allFields.Visible = overlayShows;
        FindFields(field, vehicle);
        if (!_wanted.SequenceEqual(_fields)) ShowOutlines();
        var activity = vehicle?.Activity is Driving or Working ? vehicle.Activity : null;
        if (!ReferenceEquals(activity, _activity) || (activity is not null && nowMs != _pathMs)) ShowPath(activity, nowMs);
        if (activity is not null) _path.Dash = viewHeightMetres * DashShareOfView;
    }

    private void FindFields(FieldPixels? field, Vehicle? vehicle)
    {
        _wanted.Clear();
        if (field is not null) _wanted.Add(field);
        for (var i = 0; i < vehicle?.Steps.Count; i++)
        {
            FieldId? id = vehicle.Steps[i] switch
            {
                WorkField work => work.Field,
                SupportJob support => support.Field,
                _ => null,
            };
            if (id is { } worked && _simulation.Field(worked)!.Pixels is var pixels && !_wanted.Contains(pixels)) _wanted.Add(pixels);
        }
    }

    private void ShowOutlines()
    {
        _fields.Clear();
        _fields.AddRange(_wanted);
        _outline.Clear();
        foreach (var field in _fields) FieldOutline.AddTo(_outline, field.Field);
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
            case Working { Pass: { } pass }:
                pass.AddPathAhead(nowMs, _poses);
                break;
            default:
                return;
        }
        foreach (var pose in _poses) _points.Add(new Vector2((float)pose.XPx, (float)pose.YPx));
        _path.Add(_points, closed: false);
    }
}
