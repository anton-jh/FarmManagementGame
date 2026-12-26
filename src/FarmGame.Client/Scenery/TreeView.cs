using FarmGame.Client.Shapes;
using FarmGame.Client.Style;
using FarmGame.Client.Terrain;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Geometry;
using Godot;

namespace FarmGame.Client.Scenery;

/// <summary>Trees in the map's woods, and bushes with the odd tree along its boundaries. Grouped by area so those out of view aren't drawn.</summary>
public sealed partial class TreeView : Node3D
{
    private enum Plant { Oak, Ash, Conifer, Bush }

    private const float GroupSizeMetres = 256;
    private const float WoodSpacingMetres = 9;
    private const float HedgeSpacingMetres = 2.6f;
    private const float ClearOfWaterMetres = 3;
    private const float ClearOfRoadMetres = 3;

    private readonly Dictionary<(Plant Plant, int Column, int Row), List<(Transform3D At, Color Tint)>> _groups = [];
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

        foreach (var ((plant, _, _), trees) in _groups.OrderBy(g => g.Key)) AddChild(Group(plant, trees));
    }

    private void PlantWood(PixelSpans pixels, Random random)
    {
        var step = WoodSpacingMetres / _surface.MetresPerPixel;
        for (double y = pixels.Top + step / 2; y < pixels.Bottom; y += step)
        for (double x = pixels.Left + step / 2; x < pixels.Right; x += step)
        {
            var px = x + (random.NextDouble() - 0.5) * step * 0.8;
            var py = y + (random.NextDouble() - 0.5) * step * 0.8;
            if (!pixels.Contains((int)px, (int)py)) continue;
            Add(random.NextSingle() < 0.25f ? Plant.Conifer : Broadleaf(random), _surface.At(px, py), 0.8f + random.NextSingle() * 0.6f, random);
        }
    }

    private void PlantHedge(List<Vector3> line, Random random)
    {
        for (var i = 1; i < line.Count; i++)
        {
            var steps = Math.Max(1, (int)(line[i].DistanceTo(line[i - 1]) / HedgeSpacingMetres));
            for (var s = 0; s < steps; s++)
            {
                var at = line[i - 1].Lerp(line[i], (s + random.NextSingle() * 0.4f) / steps);
                at.Y = _surface.HeightAt(at.X, at.Z);
                Add(Plant.Bush, at, 0.7f + random.NextSingle() * 0.7f, random);
                if (random.NextSingle() < 0.05f) Add(Broadleaf(random), at, 0.7f + random.NextSingle() * 0.7f, random);
            }
        }
    }

    private static Plant Broadleaf(Random random) => random.NextSingle() < 0.6f ? Plant.Oak : Plant.Ash;

    private void Add(Plant plant, Vector3 at, float scale, Random random)
    {
        var tint = 0.88f + random.NextSingle() * 0.24f;
        var turn = random.NextSingle() * Mathf.Tau;
        if (_road.Contains(((int)at.X, (int)at.Z)) || _water.Nearest(at.X, at.Z) is { BankDistance: < ClearOfWaterMetres }) return;
        var key = (plant, (int)(at.X / GroupSizeMetres), (int)(at.Z / GroupSizeMetres));
        if (!_groups.TryGetValue(key, out var group)) _groups[key] = group = [];
        group.Add((new Transform3D(new Basis(Vector3.Up, turn).Scaled(Vector3.One * scale), at), new Color(tint, tint, tint)));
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

    private static MultiMeshInstance3D Group(Plant plant, List<(Transform3D At, Color Tint)> trees)
    {
        var instances = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = Meshes[plant],
            InstanceCount = trees.Count,
        };
        for (var i = 0; i < trees.Count; i++)
        {
            instances.SetInstanceTransform(i, trees[i].At);
            instances.SetInstanceColor(i, trees[i].Tint);
        }
        return new MultiMeshInstance3D { Multimesh = instances };
    }

    private static readonly Dictionary<Plant, ArrayMesh> Meshes = new()
    {
        [Plant.Oak] = Build((shape, random) =>
        {
            shape.Cylinder(Vector3.Down, Vector3.Up * 4, 0.5f, 0.35f, 4, Palette.Bark);
            shape.Blob(new Vector3(0, 5.6f, 0), new Vector3(3.9f, 3.3f, 3.9f), 7, 4, Palette.Broadleaf.Darkened(0.35f), Palette.Broadleaf.Lightened(0.1f), random);
            shape.Blob(new Vector3(2.2f, 4.6f, 1), new Vector3(2.3f, 2, 2.3f), 6, 3, Palette.Broadleaf.Darkened(0.35f), Palette.Broadleaf, random);
            shape.Blob(new Vector3(-1.9f, 4.9f, -1.5f), new Vector3(2.4f, 2.1f, 2.4f), 6, 3, Palette.Broadleaf.Darkened(0.35f), Palette.Broadleaf, random);
        }),
        [Plant.Ash] = Build((shape, random) =>
        {
            shape.Cylinder(Vector3.Down, Vector3.Up * 4.5f, 0.4f, 0.3f, 4, Palette.Bark);
            shape.Blob(new Vector3(0, 6, 0), new Vector3(2.9f, 3.8f, 2.9f), 7, 4, Palette.Ash.Darkened(0.35f), Palette.Ash.Lightened(0.1f), random);
            shape.Blob(new Vector3(0.9f, 8.2f, -0.6f), new Vector3(1.9f, 2.2f, 1.9f), 6, 3, Palette.Ash.Darkened(0.2f), Palette.Ash.Lightened(0.12f), random);
        }),
        [Plant.Conifer] = Build((shape, _) =>
        {
            shape.Cylinder(Vector3.Down, Vector3.Up * 3, 0.4f, 0.4f, 4, Palette.Bark);
            shape.Cylinder(Vector3.Up * 1.3f, Vector3.Up * 4.5f, 3, 1.3f, 7, Palette.Conifer.Darkened(0.2f));
            shape.Cylinder(Vector3.Up * 4.4f, Vector3.Up * 3.8f, 2.3f, 0.8f, 7, Palette.Conifer);
            shape.Cylinder(Vector3.Up * 7.2f, Vector3.Up * 3.8f, 1.5f, 0.05f, 7, Palette.Conifer.Lightened(0.08f));
        }),
        [Plant.Bush] = Build((shape, random) =>
            shape.Blob(new Vector3(0, 0.9f, 0), new Vector3(1.8f, 1.5f, 1.8f), 6, 3, Palette.Hedge.Darkened(0.35f), Palette.Hedge.Lightened(0.08f), random)),
    };

    private static ArrayMesh Build(Action<ShapeBuilder, Random> add)
    {
        var shape = new ShapeBuilder();
        add(shape, new Random(2));
        return shape.ToMesh();
    }
}
