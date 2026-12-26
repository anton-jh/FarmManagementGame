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
    private enum Plant { Broadleaf, Conifer, Bush }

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
            Add(random.NextSingle() < 0.35f ? Plant.Conifer : Plant.Broadleaf, _surface.At(px, py), 0.8f + random.NextSingle() * 0.6f, random);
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
                Add(Plant.Bush, at, 0.8f + random.NextSingle() * 0.5f, random);
                if (random.NextSingle() < 0.05f) Add(Plant.Broadleaf, at, 0.8f + random.NextSingle() * 0.4f, random);
            }
        }
    }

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
        [Plant.Broadleaf] = Build(shape =>
        {
            shape.Cylinder(Vector3.Down, Vector3.Up * 4, 0.45f, 0.35f, 4, Palette.Bark);
            shape.Cylinder(Vector3.Up * 2.2f, Vector3.Up * 2.8f, 1.8f, 3.4f, 7, Palette.Broadleaf);
            shape.Cylinder(Vector3.Up * 5, Vector3.Up * 3.4f, 3.4f, 1.4f, 7, Palette.Broadleaf);
        }),
        [Plant.Conifer] = Build(shape =>
        {
            shape.Cylinder(Vector3.Down, Vector3.Up * 3, 0.4f, 0.4f, 4, Palette.Bark);
            shape.Cylinder(Vector3.Up * 1.5f, Vector3.Up * 5, 2.8f, 1.2f, 6, Palette.Conifer);
            shape.Cylinder(Vector3.Up * 5, Vector3.Up * 5.5f, 2.1f, 0.05f, 6, Palette.Conifer);
        }),
        [Plant.Bush] = Build(shape => shape.Cylinder(Vector3.Down * 0.3f, Vector3.Up * 2.4f, 1.7f, 1f, 6, Palette.Hedge)),
    };

    private static ArrayMesh Build(Action<ShapeBuilder> add)
    {
        var shape = new ShapeBuilder();
        add(shape);
        return shape.ToMesh();
    }
}
