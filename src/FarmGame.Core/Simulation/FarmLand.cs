using FarmGame.Core.FieldWork;
using FarmGame.Core.Maps;
using FarmGame.Core.Routing;
using FarmGame.Core.World;

namespace FarmGame.Core.Simulation;

/// <summary>A field's pixels, also in the order they are worked.</summary>
internal sealed record LandField(FieldPixels Pixels, FieldLines Lines);

/// <summary>What the simulation has worked out from the map. Never changes, so copies of a simulation share it.</summary>
internal sealed class FarmLand
{
    /// <param name="graph">The map's travel graph.</param>
    public FarmLand(CheckedMap map, TravelGraph graph)
    {
        World = map.ToWorld();
        Graph = graph;
        Farmyards = map.Farmyards;
        Fields = map.Fields.Fields.Select(f => new LandField(f, new FieldLines(f.Pixels, WorkDirection.For(f.Field), World.MetresPerPixel, World.WidthPx))).ToArray();
        var yard = Farmyards[0].Position;
        YardPose = new VehiclePose(yard.X, yard.Y, 0, -1, false);
    }

    public WorldMap World { get; }

    public TravelGraph Graph { get; }

    /// <summary>In the map file's order.</summary>
    public IReadOnlyList<FarmyardArea> Farmyards { get; }

    /// <summary>In the map file's order.</summary>
    public IReadOnlyList<LandField> Fields { get; }

    /// <summary>Where vehicles arrive at the first farmyard and leave it.</summary>
    public VehiclePose YardPose { get; }
}
