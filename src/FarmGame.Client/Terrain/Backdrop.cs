using System.Runtime.InteropServices;
using FarmGame.Client.Overlays;
using FarmGame.Client.Style;
using Godot;

namespace FarmGame.Client.Terrain;

/// <summary>
/// The surroundings of the map: a plain surface with faint contour lines, which carry on from the heights at the
/// map's edge and even out further away. Decoration, not land.
/// </summary>
public sealed partial class Backdrop : Node3D
{
    /// <summary>How far it reaches beyond each side, as a share of the map's longer side.</summary>
    private const float Reach = 1.6f;

    private const float TexelMetres = 32;
    private const float WidestCellMetres = 96;
    private const float CellGrowth = 1.2f;
    private const float EvenOutMetres = 900;
    private const float HillsMetres = 9;

    private readonly MapSurface _surface;
    private readonly Vector2 _size;
    private readonly float _averageMetres;
    private readonly FastNoiseLite _hills = new() { NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth, Seed = 5, Frequency = 1 / 700f, FractalOctaves = 3 };

    public Backdrop(MapSurface surface, HeightScale scale)
    {
        _surface = surface;
        _size = new Vector2((float)surface.World.WidthMetres, (float)surface.World.HeightMetres);
        _averageMetres = (float)surface.Heights.Metres.ToArray().Average(m => (double)m);
        var reach = Math.Max(_size.X, _size.Y) * Reach;

        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Terrain/backdrop.gdshader") };
        material.SetShaderParameter("heights", Heights(reach));
        material.SetShaderParameter("corner", -Vector2.One * reach);
        material.SetShaderParameter("texel_metres", TexelMetres);
        material.SetShaderParameter("map_size", _size);
        material.SetShaderParameter("fade_metres", reach);
        material.SetShaderParameter("step_metres", (float)scale.StepMetres);
        material.SetShaderParameter("ground_colour", Palette.Background);
        material.SetShaderParameter("line_colour", Palette.BackdropLine);

        var spacing = surface.Heights.SpacingPx * surface.MetresPerPixel;
        float[] before = Outward(0, -reach, spacing), beyondX = Outward(_size.X, _size.X + reach, spacing), beyondY = Outward(_size.Y, _size.Y + reach, spacing);
        var acrossX = Along(surface.World.WidthPx);
        var acrossY = Along(surface.World.HeightPx);
        float[] allX = [.. before, .. acrossX[1..^1], .. beyondX];
        foreach (var (xs, zs) in new[] { (allX, before), (allX, beyondY), (before, acrossY), (beyondX, acrossY) })
            AddChild(new MeshInstance3D { Mesh = Surface(xs, zs), MaterialOverride = material, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    /// <summary>The terrain's own grid lines, so the two meet without gaps.</summary>
    private float[] Along(int lengthPx) =>
        TerrainView.GridLines(0, lengthPx, _surface.Heights.SpacingPx).Select(px => px * _surface.MetresPerPixel).ToArray();

    /// <summary>Lines from the map's edge outward, further and further apart, in rising order.</summary>
    private static float[] Outward(float edge, float end, float spacing)
    {
        var lines = new List<float> { edge };
        var side = Math.Sign(end - edge);
        for (var at = spacing; at < Math.Abs(end - edge); at += spacing)
        {
            lines.Add(edge + side * at);
            spacing = Math.Min(spacing * CellGrowth, WidestCellMetres);
        }
        lines.Add(end);
        if (side < 0) lines.Reverse();
        return [.. lines];
    }

    private ImageTexture Heights(float reach)
    {
        int columns = (int)MathF.Ceiling((_size.X + 2 * reach) / TexelMetres) + 1, rows = (int)MathF.Ceiling((_size.Y + 2 * reach) / TexelMetres) + 1;
        var metres = new float[columns * rows];
        for (var row = 0; row < rows; row++)
        for (var column = 0; column < columns; column++)
            metres[row * columns + column] = HeightAt(new Vector2(column, row) * TexelMetres - Vector2.One * reach);
        return ImageTexture.CreateFromImage(Image.CreateFromData(columns, rows, false, Image.Format.Rf, MemoryMarshal.AsBytes(metres.AsSpan()).ToArray()));
    }

    private float HeightAt(Vector2 at)
    {
        var edge = at.Clamp(Vector2.Zero, _size);
        var away = at.DistanceTo(edge);
        if (away == 0) return _surface.HeightAt(at.X, at.Y);

        // Further out, an ever wider stretch of the edge is averaged, so its shapes soften.
        const int samples = 4;
        var along = at.X == edge.X ? Vector2.Right : at.Y == edge.Y ? Vector2.Down : Vector2.Zero;
        float sum = 0, weights = 0;
        for (var i = -samples; i <= samples; i++)
        {
            var sample = (edge + along * i * away * 0.35f / samples).Clamp(Vector2.Zero, _size);
            var weight = samples + 1 - Math.Abs(i);
            sum += weight * _surface.HeightAt(sample.X, sample.Y);
            weights += weight;
        }
        var evened = Mathf.SmoothStep(0, EvenOutMetres, away);
        return Mathf.Lerp(sum / weights, _averageMetres, evened * 0.7f) + _hills.GetNoise2D(at.X, at.Y) * HillsMetres * evened;
    }

    private ArrayMesh Surface(float[] xs, float[] zs)
    {
        var vertices = new Vector3[xs.Length * zs.Length];
        for (var j = 0; j < zs.Length; j++)
        for (var i = 0; i < xs.Length; i++)
            vertices[j * xs.Length + i] = new Vector3(xs[i], HeightAt(new Vector2(xs[i], zs[j])), zs[j]);

        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = vertices;
        arrays[(int)Mesh.ArrayType.Index] = TerrainView.GridIndices(xs.Length, zs.Length);
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        return mesh;
    }
}
