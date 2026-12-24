using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Maps.Geometry;

/// <summary>The polyline a chain of road segments follows, measured in pixels from the chain's start.</summary>
public sealed class ChainPath
{
    /// <summary>Samples are at most this far apart along the path.</summary>
    public const double SampleStepPx = 1.0;

    private readonly RoadNode[] _nodes;
    private readonly RoadSegment[] _segments;
    private readonly double[] _startPx; // distance along the path at each node

    private ChainPath(RoadNode[] nodes, RoadSegment[] segments)
    {
        _nodes = nodes;
        _segments = segments;
        _startPx = new double[nodes.Length];
        for (var i = 1; i < nodes.Length; i++)
        {
            double dx = nodes[i].Position.X - nodes[i - 1].Position.X, dy = nodes[i].Position.Y - nodes[i - 1].Position.Y;
            _startPx[i] = _startPx[i - 1] + Math.Sqrt(dx * dx + dy * dy);
        }
    }

    /// <summary>The entrance's road, or null if its segments don't form a chain.</summary>
    public static ChainPath? Resolve(RoadNetwork roads, SectionEntrance entrance)
    {
        if (roads.ResolveChain(entrance.Segments) is not { } nodeIds) return null;
        return new ChainPath(nodeIds.Select(roads.Node).ToArray(), entrance.Segments.Select(roads.Segment).ToArray());
    }

    public IReadOnlyList<RoadNode> Nodes => _nodes;

    public double LengthPx => _startPx[^1];

    public (double X, double Y, RoadSegment Segment) PointAt(double distancePx)
    {
        distancePx = Math.Clamp(distancePx, 0, LengthPx);
        var i = 0;
        while (i < _segments.Length - 1 && _startPx[i + 1] < distancePx) i++;
        var a = _nodes[i].Position;
        var b = _nodes[i + 1].Position;
        var length = _startPx[i + 1] - _startPx[i];
        var t = length > 0 ? (distancePx - _startPx[i]) / length : 0;
        return (a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, _segments[i]);
    }

    /// <summary>The path's corners from <paramref name="fromPx"/> to <paramref name="toPx"/>: both ends and every node between.</summary>
    public IReadOnlyList<(double X, double Y)> Polyline(double fromPx, double toPx)
    {
        var points = new List<(double X, double Y)>();
        var (x0, y0, _) = PointAt(fromPx);
        points.Add((x0, y0));
        for (var i = 1; i < _nodes.Length - 1; i++)
            if (_startPx[i] > fromPx && _startPx[i] < toPx) points.Add((_nodes[i].Position.X, _nodes[i].Position.Y));
        var (x1, y1, _) = PointAt(toPx);
        points.Add((x1, y1));
        return points;
    }

    /// <summary>Evenly spaced points from <paramref name="fromPx"/> to <paramref name="toPx"/> inclusive, at most <see cref="SampleStepPx"/> apart.</summary>
    public IEnumerable<(double X, double Y, RoadSegment Segment)> Samples(double fromPx, double toPx)
    {
        var count = Math.Max(1, (int)Math.Ceiling((toPx - fromPx) / SampleStepPx));
        for (var k = 0; k <= count; k++) yield return PointAt(fromPx + (toPx - fromPx) * k / count);
    }
}
