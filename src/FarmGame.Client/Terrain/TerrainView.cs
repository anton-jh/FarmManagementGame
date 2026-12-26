using FarmGame.Client.Overlays;
using FarmGame.Client.Style;
using FarmGame.Core.Ground;
using Godot;

namespace FarmGame.Client.Terrain;

/// <summary>The ground: one mesh per tile of the ground layer, coloured by the tile's texture.</summary>
public sealed partial class TerrainView : Node3D
{
    public TerrainView(MapSurface surface, GroundLayer ground, GroundTiles tiles, HeightScale scale)
    {
        var shader = GD.Load<Shader>("res://Terrain/terrain.gdshader");
        var covers = Enum.GetValues<GroundCover>();
        var steps = Enumerable.Range(0, scale.Steps).Select(i => Palette.HeightStep(i, scale.Steps)).ToArray();
        for (var row = 0; row < ground.TileRows; row++)
        for (var column = 0; column < ground.TileColumns; column++)
        {
            var material = new ShaderMaterial { Shader = shader };
            material.SetShaderParameter("ground", tiles.Covers(column, row));
            material.SetShaderParameter("fields", tiles.Fields(column, row));
            material.SetShaderParameter("cover_colours", covers.Select(Palette.Ground).ToArray());
            material.SetShaderParameter("overlay_colours", covers.Select(Palette.Overlay).ToArray());
            material.SetShaderParameter("heights", surface.HeightTexture);
            material.SetShaderParameter("height_spacing_metres", surface.Heights.SpacingPx * surface.MetresPerPixel);
            material.SetShaderParameter("height_colours", steps);
            material.SetShaderParameter("height_steps", scale.Steps);
            material.SetShaderParameter("height_from", (float)scale.FromMetres);
            material.SetShaderParameter("height_step_metres", (float)scale.StepMetres);

            var left = column * GroundLayer.TileSizePx;
            var top = row * GroundLayer.TileSizePx;
            var right = Math.Min(left + GroundLayer.TileSizePx, ground.WidthPx);
            var bottom = Math.Min(top + GroundLayer.TileSizePx, ground.HeightPx);
            AddChild(new MeshInstance3D { Mesh = TileMesh(surface, left, top, right, bottom), MaterialOverride = material });
        }
    }

    /// <summary>Follows the height grid, so the mesh is exactly the surface <see cref="MapSurface"/> gives.</summary>
    private static ArrayMesh TileMesh(MapSurface surface, int left, int top, int right, int bottom)
    {
        var xs = GridLines(left, right, surface.Heights.SpacingPx);
        var ys = GridLines(top, bottom, surface.Heights.SpacingPx);
        var vertices = new Vector3[xs.Length * ys.Length];
        var normals = new Vector3[vertices.Length];
        var uvs = new Vector2[vertices.Length];
        for (var j = 0; j < ys.Length; j++)
        for (var i = 0; i < xs.Length; i++)
        {
            var v = j * xs.Length + i;
            vertices[v] = surface.At(xs[i], ys[j]);
            normals[v] = NormalAt(surface, xs[i], ys[j]);
            uvs[v] = new Vector2(xs[i] - left, ys[j] - top);
        }

        var indices = new int[(xs.Length - 1) * (ys.Length - 1) * 6];
        var o = 0;
        for (var j = 0; j + 1 < ys.Length; j++)
        for (var i = 0; i + 1 < xs.Length; i++)
        {
            int a = j * xs.Length + i, b = a + 1, c = a + xs.Length, d = c + 1;
            foreach (var index in (ReadOnlySpan<int>)[a, b, d, a, d, c]) indices[o++] = index;
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.TexUV] = uvs;
        arrays[(int)Mesh.ArrayType.Index] = indices;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }

    /// <summary>The height grid's lines from one edge to the other, with both edges.</summary>
    internal static int[] GridLines(int from, int to, int spacing)
    {
        var lines = new List<int> { from };
        for (var at = (from / spacing + 1) * spacing; at < to; at += spacing) lines.Add(at);
        lines.Add(to);
        return [.. lines];
    }

    private static Vector3 NormalAt(MapSurface surface, int xPx, int yPx)
    {
        float s = surface.Heights.SpacingPx;
        var acrossX = surface.Heights.HeightAt(xPx + s, yPx) - surface.Heights.HeightAt(xPx - s, yPx);
        var acrossY = surface.Heights.HeightAt(xPx, yPx + s) - surface.Heights.HeightAt(xPx, yPx - s);
        return new Vector3(-acrossX, 2 * s * surface.MetresPerPixel, -acrossY).Normalized();
    }
}
