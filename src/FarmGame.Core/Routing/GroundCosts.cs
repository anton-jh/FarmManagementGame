using FarmGame.Core.Ground;

namespace FarmGame.Core.Routing;

/// <summary>What driving over the ground costs one vehicle now (07, Driving). A cost is a weighted driving time.</summary>
internal readonly struct GroundCosts(TravelGraph graph, DrivingRules rules, GroundLayer ground, DrivingSpeeds speeds)
{
    private readonly double _cropWeight = rules.StandingCropWeight * speeds.StandingCropWeight;

    /// <summary>For a map pixel of the best ground there is.</summary>
    public double LeastPerPx { get; } = rules.FieldWeight / speeds.FieldKmPerHour;

    /// <summary>How many times more a pixel of a cell costs.</summary>
    public double WeightOf(int cell)
    {
        var (x, y, isHeadland) = (graph.Cells[cell].X, graph.Cells[cell].Y, graph.Cells[cell].IsHeadland);
        return rules.WeightOf(isHeadland) * (ground[x, y].IsStandingCrop() ? _cropWeight : 1);
    }

    /// <summary>From a cell with this weight to a neighbour.</summary>
    public double To(TravelGraph.Neighbour next, double weight) => next.LengthPx * LeastPerPx * (weight + WeightOf(next.Cell)) / 2;
}
