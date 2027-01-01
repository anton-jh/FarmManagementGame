using FarmGame.Client.Scenery;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using FarmGame.Core.Maps.Geometry;
using Godot;

namespace FarmGame.Client.Terrain;

/// <summary>Where no grass grows outside the fields: roads, water, farmyards and buildings. Only for looks.</summary>
public static class BareGround
{
    /// <summary>Kept free beside roads and water, so grass doesn't hang over them.</summary>
    private const double ClearMetres = 1;

    /// <summary>One byte for each map pixel: 255 where it is bare, otherwise 0.</summary>
    public static byte[] Mark(CheckedMap map, int widthPx, int heightPx, double metresPerPixel)
    {
        var bare = new byte[widthPx * heightPx];
        var definition = map.Definition;
        var roads = definition.Roads();
        foreach (var segment in roads.Segments)
            MarkLine(roads.Node(segment.From).Position, roads.Node(segment.To).Position, SceneryView.ShoulderWidthMetres / 2 + ClearMetres);
        foreach (var water in definition.Watercourses)
            for (var i = 1; i < water.Points.Count; i++)
                MarkLine(water.Points[i - 1], water.Points[i], water.WidthMetres / 2 + ClearMetres);
        foreach (var farmyard in definition.Farmyards)
        {
            var pixels = FieldRasteriser.Rasterise(farmyard.Outline, widthPx, heightPx);
            for (var y = pixels.Top; y < pixels.Bottom; y++)
            {
                var runs = pixels.Row(y);
                for (var i = 0; i < runs.Length; i += 2) MarkRow(y, runs[i], runs[i + 1]);
            }
        }
        foreach (var building in definition.Buildings)
            for (var y = Math.Max(building.Corner.Y, 0); y < Math.Min(building.Corner.Y + building.DepthPx, heightPx); y++)
                MarkRow(y, Math.Max(building.Corner.X, 0), Math.Min(building.Corner.X + building.WidthPx, widthPx));
        return bare;

        void MarkRow(int y, int from, int to) => bare.AsSpan(y * widthPx + from, Math.Max(to - from, 0)).Fill(255);

        void MarkLine(PixelPoint from, PixelPoint to, double reachMetres)
        {
            var reach = (float)(reachMetres / metresPerPixel);
            Vector2 a = new(from.X, from.Y), b = new(to.X, to.Y);
            var box = new Rect2(a, Vector2.Zero).Expand(b).Grow(reach);
            for (var y = Math.Max((int)box.Position.Y, 0); y <= Math.Min((int)box.End.Y, heightPx - 1); y++)
            for (var x = Math.Max((int)box.Position.X, 0); x <= Math.Min((int)box.End.X, widthPx - 1); x++)
            {
                var middle = new Vector2(x + 0.5f, y + 0.5f);
                if (middle.DistanceTo(Geometry2D.GetClosestPointToSegment(middle, a, b)) <= reach) bare[y * widthPx + x] = 255;
            }
        }
    }
}
