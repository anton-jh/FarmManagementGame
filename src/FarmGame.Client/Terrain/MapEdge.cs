using FarmGame.Client.Shapes;
using FarmGame.Client.Style;
using Godot;

namespace FarmGame.Client.Terrain;

/// <summary>The cut sides of the map, so it looks like a slab lifted out of the landscape.</summary>
public static class MapEdge
{
    private const float DepthBelowLowestMetres = 60f;

    public static MeshInstance3D Create(MapSurface surface)
    {
        var shape = new ShapeBuilder();
        int width = surface.World.WidthPx, height = surface.World.HeightPx, spacing = surface.Heights.SpacingPx;
        var floor = surface.Heights.MinMetres - DepthBelowLowestMetres;
        var xs = TerrainView.GridLines(0, width, spacing);
        var ys = TerrainView.GridLines(0, height, spacing);
        for (var i = 1; i < xs.Length; i++)
        {
            AddSide(shape, surface.At(xs[i - 1], 0), surface.At(xs[i], 0), Vector3.Forward, floor);
            AddSide(shape, surface.At(xs[i - 1], height), surface.At(xs[i], height), Vector3.Back, floor);
        }
        for (var i = 1; i < ys.Length; i++)
        {
            AddSide(shape, surface.At(0, ys[i - 1]), surface.At(0, ys[i]), Vector3.Left, floor);
            AddSide(shape, surface.At(width, ys[i - 1]), surface.At(width, ys[i]), Vector3.Right, floor);
        }
        return shape.ToNode(castShadow: false);
    }

    private static void AddSide(ShapeBuilder shape, Vector3 a, Vector3 b, Vector3 outward, float floor)
    {
        var from = 0f;
        foreach (var (colour, to) in Palette.CutEdge)
        {
            Vector3 Down(Vector3 p, float depth) => new(p.X, Math.Max(floor, p.Y - depth), p.Z);
            shape.Quad(Down(a, from), Down(b, from), Down(b, to), Down(a, to), outward, colour);
            from = to;
        }
    }
}
