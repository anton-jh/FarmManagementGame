using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Client.Terrain;

/// <summary>How far each field pixel is from its field's edge, for drawing verges and headlands.</summary>
public static class FieldEdges
{
    /// <summary>What a step between neighbouring pixels adds; a pixel's side is 4, so a byte reaches about 60 pixels.</summary>
    public const int PerPixel = 4;

    private const int PerDiagonal = 6;

    /// <summary>A place well inside each field, in map pixels and the layer's order.</summary>
    /// <param name="distances">From <see cref="Distances"/>.</param>
    public static IReadOnlyList<PixelPoint> Middles(FieldLayer fields, byte[] distances) => fields.Fields.Select(f => MiddleOf(f, fields, distances)).ToList();

    private static PixelPoint MiddleOf(FieldPixels field, FieldLayer fields, byte[] distances)
    {
        // The pixels that are furthest from the edge.
        var furthest = new List<(int X, int Y)>();
        var most = -1;
        var pixels = field.Pixels;
        for (var y = pixels.Top; y < pixels.Bottom; y++)
        {
            var row = pixels.Row(y);
            for (var r = 0; r < row.Length; r += 2)
            for (var x = row[r]; x < row[r + 1]; x++)
            {
                var distance = distances[y * fields.WidthPx + x];
                if (distance < most) continue;
                if (distance > most) furthest.Clear();
                most = distance;
                furthest.Add((x, y));
            }
        }

        // There can be several places as wide, with their average between them.
        double middleX = furthest.Average(p => p.X), middleY = furthest.Average(p => p.Y);
        var (nearestX, nearestY) = furthest.MinBy(p => (p.X - middleX) * (p.X - middleX) + (p.Y - middleY) * (p.Y - middleY));
        return new PixelPoint(nearestX, nearestY);
    }

    /// <summary>The distance of every map pixel from its field's edge, <see cref="PerPixel"/> to a pixel, at most 255. 0 outside fields.</summary>
    public static byte[] Distances(FieldLayer fields)
    {
        int width = fields.WidthPx, height = fields.HeightPx;
        var owner = new ushort[width * height];
        for (var i = 0; i < fields.Fields.Count; i++)
        {
            var pixels = fields.Fields[i].Pixels;
            for (var y = pixels.Top; y < pixels.Bottom; y++)
            {
                var row = pixels.Row(y);
                for (var r = 0; r < row.Length; r += 2) owner.AsSpan(y * width + row[r], row[r + 1] - row[r]).Fill((ushort)(i + 1));
            }
        }

        // Two sweeps, each taking the shortest way through the neighbours already done.
        var distance = new byte[owner.Length];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
            Sweep(x, y, -1, 255);
        for (var y = height - 1; y >= 0; y--)
        for (var x = width - 1; x >= 0; x--)
            Sweep(x, y, 1, distance[y * width + x]);
        return distance;

        void Sweep(int x, int y, int side, int best)
        {
            var at = y * width + x;
            if (owner[at] == 0) return;
            best = Math.Min(best, Through(x + side, y, at, PerPixel));
            best = Math.Min(best, Through(x, y + side, at, PerPixel));
            best = Math.Min(best, Through(x + side, y + side, at, PerDiagonal));
            best = Math.Min(best, Through(x - side, y + side, at, PerDiagonal));
            distance[at] = (byte)best;
        }

        int Through(int x, int y, int from, int step)
        {
            // The map's edge isn't a field's edge.
            if (x < 0 || y < 0 || x >= width || y >= height) return 255;
            var at = y * width + x;
            return owner[at] == owner[from] ? distance[at] + step : step / 2;
        }
    }
}
