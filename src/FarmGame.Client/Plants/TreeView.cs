using FarmGame.Client.Scenery;
using FarmGame.Client.Terrain;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Geometry;
using Godot;

namespace FarmGame.Client.Plants;

/// <summary>
/// Trees in the map's woods, and hedges with the odd tree along its boundaries. Grouped by area, so those out of view
/// aren't drawn. Further from the camera they lose their leaves, and then become a single simple shape.
/// </summary>
public sealed partial class TreeView : Node3D
{
    private const float GroupSizeMetres = 256;
    private const float WoodSpacingMetres = 9;
    private const float HedgeSpacingMetres = 2.6f;
    private const float ClearOfWaterMetres = 3;
    private const float ClearOfRoadMetres = 3;

    /// <summary>How far trees reach outside their group's area.</summary>
    private const float TreeReachMetres = 16;

    /// <summary>Distances from the camera over which the leaves draw back into the crown.</summary>
    private static readonly Vector2 LeafMetres = new(300, 550);

    /// <summary>The distance from the camera beyond which trees are a single simple shape.</summary>
    private const float DistantMetres = 1800;

    private readonly SortedDictionary<(int Column, int Row, TreeKind Kind), List<Tree>> _groups = [];
    private readonly MapSurface _surface;
    private readonly WaterSurface _water;
    private readonly HashSet<(int, int)> _road = [];

    public TreeView(MapSurface surface, CheckedMap map, WaterSurface water, float roadWidthMetres)
    {
        _surface = surface;
        _water = water;
        MarkRoads(map.Definition, roadWidthMetres / 2 + ClearOfRoadMetres);

        var random = new Random(7);
        foreach (var wood in map.Definition.Woods)
            PlantWood(FieldRasteriser.Rasterise(wood.Outline, surface.World.WidthPx, surface.World.HeightPx), random);
        foreach (var boundary in map.Definition.Boundaries)
            PlantHedge(boundary.Points.Select(p => surface.At(p)).ToList(), random);

        var models = new TreeModels();
        var core = new ShaderMaterial { Shader = GD.Load<Shader>("res://Plants/tree_core.gdshader") };
        var leaves = new ShaderMaterial { Shader = GD.Load<Shader>("res://Plants/tree_leaves.gdshader") };
        leaves.SetShaderParameter("pictures", TreePictures.Create());
        foreach (var material in (ReadOnlySpan<ShaderMaterial>)[core, leaves]) material.SetShaderParameter("leaf_metres", LeafMetres);

        foreach (var ((column, row, kind), trees) in _groups)
        {
            // Godot measures to the middle of the box, so all of a group's trees are past a distance before it changes.
            var box = BoxOf(trees);
            var reach = box.Size.Length() / 2;
            foreach (var variant in trees.GroupBy(t => t.Variant).OrderBy(g => g.Key))
            {
                var model = models.Model(kind, variant.Key);
                AddGroup(model.Core, core, [.. variant], box, 0, DistantMetres + reach, castsShadow: true);
                AddGroup(model.Leaves, leaves, [.. variant], box, 0, LeafMetres.Y + reach, castsShadow: false);
            }
            AddGroup(models.DistantModel(kind), core, trees, box, DistantMetres + reach, 0, castsShadow: true);
        }
    }

    private readonly record struct Tree(Transform3D At, Color Tint, int Variant);

    private void PlantWood(PixelSpans pixels, Random random)
    {
        var step = WoodSpacingMetres / _surface.MetresPerPixel;
        for (double y = pixels.Top + step / 2; y < pixels.Bottom; y += step)
        for (double x = pixels.Left + step / 2; x < pixels.Right; x += step)
        {
            var px = x + (random.NextDouble() - 0.5) * step * 0.8;
            var py = y + (random.NextDouble() - 0.5) * step * 0.8;
            if (!pixels.Contains((int)px, (int)py)) continue;
            Add(random.NextSingle() < 0.25f ? TreeKind.Conifer : Broadleaf(random), _surface.At(px, py), 0.8f + random.NextSingle() * 0.6f, random);
        }
    }

    private void PlantHedge(List<Vector3> line, Random random)
    {
        for (var i = 1; i < line.Count; i++)
        {
            var steps = Math.Max(1, (int)(line[i].DistanceTo(line[i - 1]) / HedgeSpacingMetres));
            var along = line[i] - line[i - 1];
            for (var s = 0; s < steps; s++)
            {
                var at = line[i - 1].Lerp(line[i], (s + random.NextSingle() * 0.4f) / steps);
                at.Y = _surface.HeightAt(at.X, at.Z);
                Add(TreeKind.Hedge, at, 0.9f + random.NextSingle() * 0.35f, random, Mathf.Atan2(-along.Z, along.X));
                if (random.NextSingle() < 0.05f) Add(Broadleaf(random), at, 0.7f + random.NextSingle() * 0.7f, random);
            }
        }
    }

    private static TreeKind Broadleaf(Random random) => random.NextSingle() < 0.6f ? TreeKind.Oak : TreeKind.Ash;

    /// <param name="along">The direction it stands in, either way round. Null for any.</param>
    private void Add(TreeKind kind, Vector3 at, float scale, Random random, float? along = null)
    {
        var tint = 0.88f + random.NextSingle() * 0.24f;
        var any = random.NextSingle();
        if (_road.Contains(((int)at.X, (int)at.Z)) || _water.Nearest(at.X, at.Z) is { BankDistance: < ClearOfWaterMetres }) return;
        var turn = along is { } direction ? direction + (any < 0.5f ? 0 : Mathf.Pi) : any * Mathf.Tau;
        var variant = (int)(any * 1000) % TreeModels.Variants;
        var key = ((int)(at.X / GroupSizeMetres), (int)(at.Z / GroupSizeMetres), kind);
        if (!_groups.TryGetValue(key, out var group)) _groups[key] = group = [];
        group.Add(new Tree(new Transform3D(new Basis(Vector3.Up, turn).Scaled(Vector3.One * scale), at), new Color(tint, tint, tint), variant));
    }

    /// <summary>Marks the square metres too close to a road for trees.</summary>
    private void MarkRoads(MapDefinition definition, float reach)
    {
        var roads = definition.Roads();
        foreach (var segment in roads.Segments)
        {
            Vector3 a = _surface.At(roads.Node(segment.From).Position), b = _surface.At(roads.Node(segment.To).Position);
            var steps = (int)a.DistanceTo(b) + 1;
            for (var s = 0; s <= steps; s++)
            {
                var p = a.Lerp(b, (float)s / steps);
                for (var z = -reach; z <= reach; z++)
                for (var x = -reach; x <= reach; x++)
                    _road.Add(((int)(p.X + x), (int)(p.Z + z)));
            }
        }
    }

    private static Aabb BoxOf(List<Tree> trees)
    {
        var box = new Aabb(trees[0].At.Origin, Vector3.Zero);
        foreach (var tree in trees) box = box.Expand(tree.At.Origin);
        return box.Grow(TreeReachMetres);
    }

    /// <param name="toMetres">0 for no end.</param>
    private void AddGroup(ArrayMesh mesh, ShaderMaterial material, List<Tree> trees, Aabb box, float fromMetres, float toMetres, bool castsShadow)
    {
        var instances = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = mesh,
            InstanceCount = trees.Count,
        };
        for (var i = 0; i < trees.Count; i++)
        {
            instances.SetInstanceTransform(i, trees[i].At);
            instances.SetInstanceColor(i, trees[i].Tint);
        }
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = instances,
            MaterialOverride = material,
            CastShadow = castsShadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
            CustomAabb = box,
            VisibilityRangeBegin = fromMetres,
            VisibilityRangeEnd = toMetres,
        });
    }
}
