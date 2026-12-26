using FarmGame.Client.Style;
using FarmGame.Client.Terrain;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using Godot;

namespace FarmGame.Client.Crops;

/// <summary>
/// Standing crops: one plant clump per map pixel, in patches that all share one set of clumps. The shader reads each
/// pixel's cover from the ground textures, so nothing is rebuilt when crops grow or are cut. They sink into the ground
/// as the camera moves away, where the ground's own colour shows the crop.
/// </summary>
public sealed partial class CropView : Node3D
{
    private const int PatchSizePx = 64;
    private const float FullDetailDistance = 1000;
    private const float NoDetailDistance = 1500;

    private static readonly StringName CropDetail = "crop_detail";

    public CropView(MapSurface surface, GroundLayer ground, GroundTiles tiles, FieldLayer fields)
    {
        var shader = GD.Load<Shader>("res://Crops/crops.gdshader");
        var heights = HeightTexture(surface.Heights);
        var clumps = Clumps(surface.MetresPerPixel);
        var side = PatchSizePx * surface.MetresPerPixel;

        var materials = new Dictionary<(int, int), ShaderMaterial>();
        foreach (var (column, row) in FieldPatches(fields))
        {
            var tile = (Column: column * PatchSizePx / GroundLayer.TileSizePx, Row: row * PatchSizePx / GroundLayer.TileSizePx);
            if (!materials.TryGetValue(tile, out var material))
            {
                materials[tile] = material = new ShaderMaterial { Shader = shader };
                material.SetShaderParameter("ground", tiles.Covers(tile.Column, tile.Row));
                material.SetShaderParameter("fields", tiles.Fields(tile.Column, tile.Row));
                material.SetShaderParameter("heights", heights);
                material.SetShaderParameter("young_colour", Palette.Ground(GroundCover.YoungCrop));
                material.SetShaderParameter("ripe_colour", Palette.Ground(GroundCover.RipeCrop));
                material.SetShaderParameter("tile_corner", new Vector2(tile.Column, tile.Row) * GroundLayer.TileSizePx * surface.MetresPerPixel);
                material.SetShaderParameter("metres_per_pixel", surface.MetresPerPixel);
                material.SetShaderParameter("height_spacing_px", (float)surface.Heights.SpacingPx);
            }
            AddChild(new MultiMeshInstance3D
            {
                Multimesh = clumps,
                MaterialOverride = material,
                Position = new Vector3(column * side, 0, row * side),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                CustomAabb = new Aabb(new Vector3(0, surface.Heights.MinMetres, 0), new Vector3(side, surface.Heights.MaxMetres - surface.Heights.MinMetres + 2, side)),
            });
        }
    }

    /// <summary>Call each frame with the camera's distance. Map layers hide the crops, which would cover them.</summary>
    public void Show(float cameraDistance, MapLayer layer)
    {
        var detail = layer == MapLayer.None ? 1 - Mathf.SmoothStep(FullDetailDistance, NoDetailDistance, cameraDistance) : 0;
        Visible = detail > 0;
        RenderingServer.GlobalShaderParameterSet(CropDetail, detail);
    }

    /// <summary>The patches with at least one field pixel, in a fixed order.</summary>
    private static IEnumerable<(int Column, int Row)> FieldPatches(FieldLayer fields)
    {
        var patches = new SortedSet<(int, int)>();
        foreach (var field in fields.Fields)
        {
            var pixels = field.Pixels;
            for (var y = pixels.Top; y < pixels.Bottom; y++)
            {
                var runs = pixels.Row(y);
                for (var i = 0; i < runs.Length; i += 2)
                for (var column = runs[i] / PatchSizePx; column <= (runs[i + 1] - 1) / PatchSizePx; column++)
                    patches.Add((column, y / PatchSizePx));
            }
        }
        return patches;
    }

    private static MultiMesh Clumps(float metresPerPixel)
    {
        var clumps = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = ClumpMesh(metresPerPixel),
            InstanceCount = PatchSizePx * PatchSizePx,
        };
        var random = new Random(1);
        for (var i = 0; i < clumps.InstanceCount; i++)
        {
            var jitter = new Vector3(random.NextSingle() - 0.5f, 0, random.NextSingle() - 0.5f) * 0.3f;
            var at = (new Vector3(i % PatchSizePx + 0.5f, 0, i / PatchSizePx + 0.5f) + jitter) * metresPerPixel;
            clumps.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, random.NextSingle() * Mathf.Tau), at));
        }
        return clumps;
    }

    /// <summary>A block one metre tall that narrows upwards, without its underside. UV.y is the height.</summary>
    private static ArrayMesh ClumpMesh(float metresPerPixel)
    {
        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 Corner(int i, float y) =>
            new Vector3(i is 0 or 3 ? -1 : 1, 0, i < 2 ? -1 : 1) * (y > 0 ? 0.36f : 0.56f) * metresPerPixel + Vector3.Up * y;
        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
        {
            foreach (var p in (ReadOnlySpan<Vector3>)[a, b, c, a, c, d])
            {
                tool.SetNormal(normal);
                tool.SetUV(new Vector2(0, p.Y));
                tool.AddVertex(p);
            }
        }
        Face(Corner(0, 1), Corner(1, 1), Corner(2, 1), Corner(3, 1), Vector3.Up);
        for (var i = 0; i < 4; i++)
        {
            var j = (i + 1) % 4;
            Face(Corner(j, 1), Corner(i, 1), Corner(i, 0), Corner(j, 0), (Corner(i, 0) + Corner(j, 0)).Normalized());
        }
        return tool.Commit();
    }

    private static ImageTexture HeightTexture(HeightField heights)
    {
        var bytes = System.Runtime.InteropServices.MemoryMarshal.AsBytes(heights.Metres).ToArray();
        return ImageTexture.CreateFromImage(Image.CreateFromData(heights.Columns, heights.Rows, false, Image.Format.Rf, bytes));
    }
}
