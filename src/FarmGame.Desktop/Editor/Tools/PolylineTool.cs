using FarmGame.Core.Maps.Content;
using FarmGame.Desktop.Editor.Model;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace FarmGame.Desktop.Editor.Tools;

/// <summary>
/// A tool that draws a line or an outline point by point. Each click adds a snapped point. Enter, or a click on
/// the last point (so a double-click), finishes; so does a click on the first point of an outline. Backspace
/// takes back the last point and Esc drops the drawing.
/// </summary>
public abstract class PolylineTool : IEditorTool
{
    private readonly List<Snap> _points = [];
    private Snap? _cursor;

    public abstract string Name { get; }

    public abstract Keys Key { get; }

    public virtual bool NeedsScale => false;

    /// <summary>Draws an outline that closes back to its first point, rather than an open line.</summary>
    protected abstract bool Closed { get; }

    protected virtual int MinPoints => Closed ? 3 : 2;

    /// <summary>The drawing finishes by itself once it has this many points.</summary>
    protected virtual int? MaxPoints => null;

    protected abstract SnapTargets Targets { get; }

    protected abstract string StartHint { get; }

    /// <summary>Why the tool can't be used now (such as no field selected), or null.</summary>
    protected virtual string? Unavailable(IToolHost host) => null;

    protected abstract void Finish(IReadOnlyList<Snap> points, IToolHost host);

    public string Hint(IToolHost host)
    {
        if (Unavailable(host) is { } reason) return reason;
        if (_points.Count == 0) return StartHint;
        return Closed
            ? "Click to add corners. Enter, or a click on the first or last corner, finishes. Backspace takes back a corner; Esc cancels."
            : "Click to add points. Enter, or a click on the last point, finishes. Backspace takes back a point; Esc cancels.";
    }

    public void Update(ToolInput input, IToolHost host)
    {
        _cursor = input.OverMap ? host.Snap(input.World, Targets) : null;
        if (input.Backspace && _points.Count > 0) _points.RemoveAt(_points.Count - 1);
        if (input.Enter && _points.Count >= MinPoints)
        {
            Complete(host);
            return;
        }
        if (!input.Pressed || _cursor is not { } snap) return;
        if (Unavailable(host) is { } reason)
        {
            host.ShowMessage(reason);
            return;
        }
        if (_points.Count >= MinPoints && (Near(input.World, _points[^1].Point, host) || (Closed && Near(input.World, _points[0].Point, host))))
        {
            Complete(host);
            return;
        }
        if (_points.Count > 0 && snap.Point == _points[^1].Point) return;
        _points.Add(snap);
        if (_points.Count == MaxPoints) Complete(host);
    }

    public bool Cancel()
    {
        if (_points.Count == 0) return false;
        _points.Clear();
        return true;
    }

    public void Draw(ToolCanvas canvas)
    {
        for (var i = 1; i < _points.Count; i++) canvas.Line(_points[i - 1].Point, _points[i].Point, EditorStyle.DrawingThicknessPx, EditorStyle.DrawingColour);
        if (_points.Count > 0 && _cursor is { } cursor)
        {
            canvas.Line(_points[^1].Point, cursor.Point, EditorStyle.DrawingThicknessPx, EditorStyle.RubberBandColour);
            if (Closed && _points.Count > 1) canvas.Line(cursor.Point, _points[0].Point, EditorStyle.ClosingLineThicknessPx, EditorStyle.ClosingLineColour);
        }
        foreach (var point in _points) canvas.Square(point.Point, EditorStyle.CornerMarkSizePx, EditorStyle.DrawingColour);
        if (_cursor is { } snap) canvas.SnapMarker(snap);
    }

    private void Complete(IToolHost host)
    {
        var points = _points.ToList();
        _points.Clear();
        Finish(points, host);
    }

    private static bool Near(Vector2 world, PixelPoint point, IToolHost host) =>
        Vector2.Distance(world, ToolCanvas.ToVector(point)) <= host.TolerancePx;
}
