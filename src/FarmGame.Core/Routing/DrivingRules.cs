namespace FarmGame.Core.Routing;

/// <summary>
/// How much vehicles in transit avoid driving on fields (07, Driving). A route's cost is its driving time, and time on
/// a field counts this many times over. The weights apply on top of each other.
/// </summary>
/// <param name="FieldWeight">For any driving on a field.</param>
/// <param name="AwayFromHeadlandWeight">Also for driving further than <paramref name="HeadlandMetres"/> from the field's edge.</param>
/// <param name="StandingCropWeight">Also for driving through a standing crop.</param>
/// <param name="SupportStandingCropWeight">Also for driving through a standing crop on a support job.</param>
public sealed record DrivingRules(double FieldWeight, double AwayFromHeadlandWeight, double StandingCropWeight, double SupportStandingCropWeight, double HeadlandMetres)
{
    /// <summary>What driving on ground without a crop counts, on top of <see cref="FieldWeight"/>.</summary>
    internal double WeightOf(bool isHeadland) => isHeadland ? 1 : AwayFromHeadlandWeight;
}

/// <summary>How a vehicle drives when it isn't working.</summary>
/// <param name="StandingCropWeight">How much more than usual it avoids driving through a standing crop.</param>
public sealed record DrivingSpeeds(double RoadKmPerHour, double FieldKmPerHour, double StandingCropWeight = 1);
