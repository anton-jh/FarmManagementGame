using FarmGame.Core.Collections;

namespace FarmGame.Core.Maps.Content;

/// <summary>Where vehicles and implements are kept. It sits on a road node, which is where vehicles come and go.</summary>
/// <param name="Outline">The ground it covers: a closed ring of at least 3 corners around the node.</param>
public sealed record Farmyard(FarmyardId Id, string Name, RoadNodeId Node, ValueList<PixelPoint> Outline);
