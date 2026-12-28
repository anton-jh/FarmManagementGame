using FarmGame.Core.Ground;

namespace FarmGame.Core.Routing;

/// <summary>What driving over the ground costs one vehicle now (07, Driving). A cost is a weighted driving time.</summary>
internal readonly struct GroundCosts(TravelGraph graph, DrivingRules rules, GroundLayer ground, DrivingSpeeds speeds)
{
    private static readonly GroundCover[] Covers = Enum.GetValues<GroundCover>();

    // Searches ask for these all the time, so they are worked out once. By cover, first inside a field and then on its headland.
    private readonly double[] _weights = [.. WeightsOf(false, rules, speeds), .. WeightsOf(true, rules, speeds)];

    /// <summary>For a map pixel of the best ground there can be.</summary>
    public double LeastPerPx { get; } = rules.FieldWeight / speeds.FieldKmPerHour;

    /// <summary>How many times more a pixel of a cell costs.</summary>
    public double WeightOf(int cell)
    {
        ref readonly var at = ref graph.Cells[cell];
        return _weights[(at.IsHeadland ? Covers.Length : 0) + (int)ground[at.X, at.Y]];
    }

    /// <summary>From a cell with this weight to a neighbour.</summary>
    public double To(TravelGraph.Neighbour next, double weight) => next.LengthPx * LeastPerPx * (weight + WeightOf(next.Cell)) / 2;

    private static IEnumerable<double> WeightsOf(bool isHeadland, DrivingRules rules, DrivingSpeeds speeds) => Covers.Select(cover =>
        cover == GroundCover.Unfarmed ? double.NaN : rules.WeightOf(isHeadland) * rules.GroundWeights.Of(cover) * (cover.IsStandingCrop() ? speeds.StandingCropWeight : 1));
}
