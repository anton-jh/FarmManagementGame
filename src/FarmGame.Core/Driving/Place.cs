namespace FarmGame.Core.Driving;

/// <summary>Where a vehicle is in terms of what it can drive on, so a route can start from there.</summary>
public abstract record Place;

/// <summary>On a road.</summary>
/// <param name="Segment">The segment's index in <see cref="TravelGraph.Segments"/>.</param>
/// <param name="DistancePx">How far along the segment, from its From node.</param>
public sealed record RoadPlace(int Segment, double DistancePx) : Place;

/// <summary>On a field pixel that isn't blocked by a boundary.</summary>
public sealed record GroundPlace(int X, int Y) : Place;
