namespace FarmGame.Core.Routing;

/// <summary>How a field is reached from the first farmyard.</summary>
/// <param name="Access">Where the way leaves the road for the last time, as an index in <see cref="TravelGraph.Accesses"/>.</param>
/// <param name="FieldBefore">The last ground of the field it crosses right before, or null if it comes straight from the road.</param>
internal readonly record struct WayIn(int Access, GroundPlace? FieldBefore);
