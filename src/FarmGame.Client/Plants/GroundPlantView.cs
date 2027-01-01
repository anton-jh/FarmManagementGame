using FarmGame.Client.Style;
using FarmGame.Client.Terrain;
using FarmGame.Core.Ground;
using FarmGame.Core.Maps;
using Godot;

namespace FarmGame.Client.Plants;

/// <summary>
/// Standing crops and grass: a plant of two crossing faces on each map pixel, in patches that share their meshes. The
/// shader reads each pixel's cover from the ground textures, so nothing is rebuilt when crops grow or are cut. Further
/// from the camera there are fewer plants, and then they sink into the ground, whose own colour shows them.
/// </summary>
public sealed partial class GroundPlantView : Node3D
{
    private const int PatchSizePx = 64;

    /// <summary>One plant is left of each block this wide where there are fewer.</summary>
    private const int ThinnedBlockPx = 2;

    /// <summary>Distances from the camera over which plants get fewer.</summary>
    private static readonly Vector2 ThinningMetres = new(600, 900);

    /// <summary>Distances from the camera over which the last plants sink into the ground.</summary>
    private static readonly Vector2 SinkingMetres = new(1000, 1500);

    /// <summary>The same for grass, which is too short to see from as far away.</summary>
    private static readonly Vector2 GrassThinningMetres = new(200, 350), GrassSinkingMetres = new(350, 550);

    /// <summary>How far plants reach outside their patch, and above the ground.</summary>
    private const float PlantReachMetres = 2;

    public GroundPlantView(MapSurface surface, GroundLayer ground, GroundTiles tiles, FieldLayer fields)
    {
        var shader = GD.Load<Shader>("res://Plants/ground_plants.gdshader");
        var pictures = GroundPlantPictures.Create();
        var patchNoise = NoiseTextures.Patches();
        var lasting = LastingPlants();
        ArrayMesh all = PatchMesh(surface.MetresPerPixel, lasting, onlyLasting: false), thinned = PatchMesh(surface.MetresPerPixel, lasting, onlyLasting: true);

        var materials = new Dictionary<(int, int), ShaderMaterial>();
        var farmed = FieldPatches(fields);
        for (var row = 0; row * PatchSizePx < ground.HeightPx; row++)
        for (var column = 0; column * PatchSizePx < ground.WidthPx; column++)
        {
            var tile = (Column: column * PatchSizePx / GroundLayer.TileSizePx, Row: row * PatchSizePx / GroundLayer.TileSizePx);
            if (!materials.TryGetValue(tile, out var material))
            {
                materials[tile] = material = new ShaderMaterial { Shader = shader };
                material.SetShaderParameter("ground", tiles.Covers(tile.Column, tile.Row));
                material.SetShaderParameter("fields", tiles.Fields(tile.Column, tile.Row));
                material.SetShaderParameter("heights", surface.HeightTexture);
                material.SetShaderParameter("patch_noise", patchNoise);
                material.SetShaderParameter("pictures", pictures);
                material.SetShaderParameter("pictures_per_kind", GroundPlantPictures.PerKind);
                material.SetShaderParameter("grass_base", Palette.Ground(GroundCover.Unfarmed));
                material.SetShaderParameter("young_colour", Palette.Ground(GroundCover.YoungCrop));
                material.SetShaderParameter("ripe_colour", Palette.Ground(GroundCover.RipeCrop));
                material.SetShaderParameter("tile_corner_px", new Vector2I(tile.Column, tile.Row) * GroundLayer.TileSizePx);
                material.SetShaderParameter("metres_per_pixel", surface.MetresPerPixel);
                material.SetShaderParameter("height_spacing_px", (float)surface.Heights.SpacingPx);
                material.SetShaderParameter("thinning_metres", ThinningMetres);
                material.SetShaderParameter("sinking_metres", SinkingMetres);
                material.SetShaderParameter("grass_thinning_metres", GrassThinningMetres);
                material.SetShaderParameter("grass_sinking_metres", GrassSinkingMetres);
            }

            // Godot measures to the middle of the box, so the meshes change once the whole patch is past the distance.
            var box = PatchBox(surface, column, row);
            var halfSize = box.Size.Length() / 2;
            var (thinnedFrom, sunkFrom) = farmed.Contains((column, row)) ? (ThinningMetres.Y, SinkingMetres.Y) : (GrassThinningMetres.Y, GrassSinkingMetres.Y);
            AddPatch(all, 0, thinnedFrom + halfSize);
            AddPatch(thinned, thinnedFrom + halfSize, sunkFrom + halfSize);

            void AddPatch(ArrayMesh mesh, float fromMetres, float toMetres) => AddChild(new MeshInstance3D
            {
                Mesh = mesh,
                MaterialOverride = material,
                Position = new Vector3(column, 0, row) * PatchSizePx * surface.MetresPerPixel,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                CustomAabb = box,
                VisibilityRangeBegin = fromMetres,
                VisibilityRangeEnd = toMetres,
            });
        }
    }

    /// <summary>The patches with at least one field pixel.</summary>
    private static HashSet<(int Column, int Row)> FieldPatches(FieldLayer fields)
    {
        var patches = new HashSet<(int, int)>();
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

    /// <summary>The room a patch's plants take, from its corner.</summary>
    private static Aabb PatchBox(MapSurface surface, int column, int row)
    {
        int left = column * PatchSizePx, top = row * PatchSizePx;
        float lowest = float.MaxValue, highest = float.MinValue;
        foreach (var y in TerrainView.GridLines(top, top + PatchSizePx, surface.Heights.SpacingPx))
        foreach (var x in TerrainView.GridLines(left, left + PatchSizePx, surface.Heights.SpacingPx))
        {
            var height = surface.Heights.HeightAt(x, y);
            lowest = Math.Min(lowest, height);
            highest = Math.Max(highest, height);
        }
        var side = PatchSizePx * surface.MetresPerPixel;
        return new Aabb(new Vector3(0, lowest, 0), new Vector3(side, highest - lowest, side)).Grow(PlantReachMetres);
    }

    /// <summary>Which of a patch's plants are left where there are fewer: a random one in each block, so they don't stand in rows.</summary>
    private static bool[] LastingPlants()
    {
        var lasting = new bool[PatchSizePx * PatchSizePx];
        var random = new Random(1);
        for (var y = 0; y < PatchSizePx; y += ThinnedBlockPx)
        for (var x = 0; x < PatchSizePx; x += ThinnedBlockPx)
            lasting[(y + random.Next(ThinnedBlockPx)) * PatchSizePx + x + random.Next(ThinnedBlockPx)] = true;
        return lasting;
    }

    /// <summary>All of a plant's vertices are in the middle of its map pixel. The shader spreads them out by their UV.</summary>
    private static ArrayMesh PatchMesh(float metresPerPixel, bool[] lasting, bool onlyLasting)
    {
        var vertices = new List<Vector3>();
        var corners = new List<Vector2>();
        var faces = new List<Vector2>();
        var indices = new List<int>();
        for (var i = 0; i < lasting.Length; i++)
        {
            if (onlyLasting && !lasting[i]) continue;
            var middle = new Vector3(i % PatchSizePx + 0.5f, 0, i / PatchSizePx + 0.5f) * metresPerPixel;
            for (var face = 0; face < 2; face++)
            {
                var first = vertices.Count;
                foreach (var corner in (ReadOnlySpan<Vector2>)[new(-0.5f, 0), new(0.5f, 0), new(0.5f, 1), new(-0.5f, 1)])
                {
                    vertices.Add(middle);
                    corners.Add(corner);
                    faces.Add(new Vector2(face, lasting[i] ? 1 : 0));
                }
                foreach (var corner in (ReadOnlySpan<int>)[0, 1, 2, 0, 2, 3]) indices.Add(first + corner);
            }
        }

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = corners.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = faces.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
