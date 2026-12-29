using FarmGame.Client.Hud;
using FarmGame.Client.Style;
using FarmGame.Client.Terrain;
using FarmGame.Client.Vehicles;
using FarmGame.Core.Maps;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Marks;

/// <summary>Outlines what a click would select, or what something is dragged to in the look of when that takes effect: the edges of a field or farmyard, or a box on the ground around a vehicle or implement. What is in a farmyard has none.</summary>
public sealed partial class HoverMark : Node3D
{
    /// <summary>The least width and length of the box on screen, so that it can be seen around the smallest machine.</summary>
    private const float MinBoxPx = 22;

    /// <summary>The length on screen of a dash and its gap together.</summary>
    private const float DashPx = 16;

    private readonly VehicleView _vehicles;
    private readonly ScreenLine _line;
    private readonly Vector2[] _corners = new Vector2[4];
    private readonly Vector2[] _shownCorners = new Vector2[4];
    private object? _shown;
    private OrderTiming? _shownTiming;
    private float _shownDash;

    public HoverMark(MapSurface surface, VehicleView vehicles)
    {
        _vehicles = vehicles;
        _line = new ScreenLine(surface, Palette.HoverOutline, 2);
        AddChild(_line);
    }

    /// <param name="hovered">The <see cref="Vehicle"/>, <see cref="FarmImplement"/>, <see cref="FarmyardArea"/> or <see cref="FieldPixels"/> under the pointer, if any.</param>
    /// <param name="timing">When an order given by dropping something there takes effect, or null if nothing is dragged.</param>
    public void Show(object? hovered, OrderTiming? timing, float metresPerScreenPx)
    {
        if (timing != _shownTiming)
        {
            _shownTiming = timing;
            _line.Colour = timing is { } shown ? OrderMark.Colour(shown) : Palette.HoverOutline;
        }
        var dash = timing == OrderTiming.Planned ? DashPx * metresPerScreenPx : 0;
        if (dash != _shownDash) _line.Dash = _shownDash = dash;
        var marked = hovered is Vehicle or FarmImplement ? _vehicles.OnMap(hovered) : hovered;
        var isNew = marked != _shown;
        _shown = marked;
        switch (marked)
        {
            case null:
                if (isNew) _line.Clear();
                break;
            case FieldPixels field:
                if (!isNew) break;
                _line.Clear();
                FieldOutline.AddTo(_line, field.Field);
                break;
            case FarmyardArea farmyard:
                if (!isNew) break;
                _line.Clear();
                _line.Add(farmyard.Farmyard.Outline.Select(p => new Vector2(p.X, p.Y)).ToArray(), closed: true);
                break;
            default:
                _vehicles.BoxAround(marked, MinBoxPx * metresPerScreenPx, _corners);
                if (!isNew && _corners.AsSpan().SequenceEqual(_shownCorners)) break;
                _corners.CopyTo(_shownCorners, 0);
                _line.Clear();
                _line.Add(_corners, closed: true);
                break;
        }
    }
}
