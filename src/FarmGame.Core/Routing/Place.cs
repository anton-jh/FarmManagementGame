using System.Text.Json.Serialization;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Routing;

/// <summary>Where a vehicle is in terms of what it can drive on, so a route can start from there.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(RoadPlace), "road")]
[JsonDerivedType(typeof(GroundPlace), "ground")]
public abstract record Place;

/// <summary>On a road.</summary>
/// <param name="DistancePx">How far along the segment, from its From node.</param>
public sealed record RoadPlace(RoadSegmentId Segment, double DistancePx) : Place;

/// <summary>On a field pixel that isn't blocked by a boundary.</summary>
public sealed record GroundPlace(int X, int Y) : Place;
