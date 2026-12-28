using FarmGame.Core.Ground;

namespace FarmGame.Core.Routing;

/// <summary>
/// How much vehicles in transit avoid driving on fields (07, Driving). A route's cost is its driving time, and time on
/// a field counts this many times over. The weights apply on top of each other.
/// </summary>
/// <param name="FieldWeight">For any driving on a field.</param>
/// <param name="AwayFromHeadlandWeight">Also for driving further than <paramref name="HeadlandMetres"/> from the field's edge.</param>
/// <param name="GroundWeights">Also for what is on the ground.</param>
/// <param name="SupportStandingCropWeight">Also for driving through a standing crop on a support job.</param>
public sealed record DrivingRules(double FieldWeight, double AwayFromHeadlandWeight, GroundWeights GroundWeights, double SupportStandingCropWeight, double HeadlandMetres)
{
    /// <summary>What driving counts for where on a field it is, on top of <see cref="FieldWeight"/>.</summary>
    internal double WeightOf(bool isHeadland) => isHeadland ? 1 : AwayFromHeadlandWeight;
}

/// <summary>How much driving over each ground cover is avoided. 1 is not at all.</summary>
public sealed record GroundWeights(double Stubble, double Cultivated, double Drilled, double YoungCrop, double RipeCrop)
{
    internal double Of(GroundCover cover) => cover switch
    {
        GroundCover.Stubble => Stubble,
        GroundCover.Cultivated => Cultivated,
        GroundCover.Drilled => Drilled,
        GroundCover.YoungCrop => YoungCrop,
        GroundCover.RipeCrop => RipeCrop,
        _ => throw new ArgumentOutOfRangeException(nameof(cover), cover, "Not the ground of a field."),
    };
}

/// <summary>How a vehicle drives when it isn't working.</summary>
/// <param name="StandingCropWeight">How much more than usual it avoids driving through a standing crop.</param>
public sealed record DrivingSpeeds(double RoadKmPerHour, double FieldKmPerHour, double StandingCropWeight = 1);
