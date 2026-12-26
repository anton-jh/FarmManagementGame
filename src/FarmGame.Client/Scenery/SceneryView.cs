using FarmGame.Client.Shapes;
using FarmGame.Client.Style;
using FarmGame.Client.Terrain;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;
using Godot;

namespace FarmGame.Client.Scenery;

/// <summary>Everything that stands still on the map: roads, water, buildings, and trees in woods and hedges.</summary>
public sealed partial class SceneryView : Node3D
{
    /// <summary>Roads have no width on the map (02, Map files); this is only how they are drawn.</summary>
    private const float RoadWidthMetres = 6;
    private const float ShoulderWidthMetres = 9;
    private const float RoadLiftMetres = 0.25f;
    private const float BridgeLiftMetres = 1.2f;
    private const float BridgeRampMetres = 25;
    private const float YardMarginMetres = 10;

    private readonly MapSurface _surface;

    public SceneryView(MapSurface surface, CheckedMap map)
    {
        _surface = surface;
        var definition = map.Definition;
        var water = new WaterSurface(surface, definition.Watercourses);

        AddChild(Yard(definition));
        AddChild(Roads(definition, water));
        AddChild(Water(water));
        AddChild(Buildings(definition));
        AddChild(new TreeView(surface, map, water, RoadWidthMetres));
    }

    private MeshInstance3D Roads(MapDefinition definition, WaterSurface water)
    {
        float HeightAt(float x, float z)
        {
            var ground = _surface.HeightAt(x, z) + RoadLiftMetres;
            if (water.Nearest(x, z) is not { } nearest || nearest.BankDistance > BridgeRampMetres) return ground;
            var onBridge = 1 - Mathf.SmoothStep(4, BridgeRampMetres, nearest.BankDistance);
            return Math.Max(ground, Mathf.Lerp(ground, nearest.Level + BridgeLiftMetres, onBridge));
        }

        var shape = new ShapeBuilder();
        var roads = definition.Roads();
        foreach (var segment in roads.Segments)
        {
            Vector3[] line = [_surface.At(roads.Node(segment.From).Position), _surface.At(roads.Node(segment.To).Position)];
            Ribbon.Add(shape, line, ShoulderWidthMetres, Palette.RoadShoulder, (x, z) => HeightAt(x, z) - RoadLiftMetres / 2);
            Ribbon.Add(shape, line, RoadWidthMetres, Palette.Road, HeightAt);
        }
        return shape.ToNode(castShadow: false);
    }

    private static MeshInstance3D Water(WaterSurface water)
    {
        var shape = new ShapeBuilder();
        foreach (var (line, width) in water.Courses)
            // Wider than the water so it meets the banks.
            Ribbon.Add(shape, line, width * 1.5f, Palette.Water, (x, z) => water.Nearest(x, z)!.Value.Level);
        return shape.ToNode(castShadow: false);
    }

    private MeshInstance3D Buildings(MapDefinition definition)
    {
        var shape = new ShapeBuilder();
        foreach (var building in definition.Buildings)
        {
            var (centre, size) = Footprint(building);
            var height = (float)building.HeightMetres;
            switch (building.Kind)
            {
                case BuildingKind.Barn:
                    shape.Box(centre + Vector3.Down, new Vector3(size.X, height + 1, size.Y), Palette.BarnWall);
                    shape.GableRoof(centre + Vector3.Up * height, size.X + 1.2f, size.Y + 1.2f, Math.Min(size.X, size.Y) * 0.28f, Palette.BarnRoof);
                    break;
                case BuildingKind.Silo:
                    var radius = Math.Min(size.X, size.Y) / 2;
                    shape.Cylinder(centre + Vector3.Down, Vector3.Up * (height + 1), radius, radius, 14, Palette.Silo);
                    shape.Cylinder(centre + Vector3.Up * height, Vector3.Up * radius * 0.6f, radius, radius * 0.15f, 14, Palette.BarnRoof);
                    break;
                default:
                    throw new InvalidOperationException($"Unknown building {building.Kind}.");
            }
        }
        return shape.ToNode();
    }

    /// <summary>Gravel around the buildings, which stand on level ground.</summary>
    private MeshInstance3D Yard(MapDefinition definition)
    {
        var shape = new ShapeBuilder();
        foreach (var building in definition.Buildings)
        {
            var (centre, size) = Footprint(building);
            var line = size.X >= size.Y ? new Vector3(size.X / 2, 0, 0) : new Vector3(0, 0, size.Y / 2);
            Ribbon.Add(shape, [centre - line, centre + line], Math.Min(size.X, size.Y) + 2 * YardMarginMetres, Palette.Yard, (x, z) => _surface.HeightAt(x, z) + RoadLiftMetres / 2);
        }
        return shape.ToNode(castShadow: false);
    }

    private (Vector3 Centre, Vector2 Size) Footprint(Building building) =>
        (_surface.At(building.Corner.X + building.WidthPx / 2.0, building.Corner.Y + building.DepthPx / 2.0),
            new Vector2(building.WidthPx, building.DepthPx) * _surface.MetresPerPixel);
}
