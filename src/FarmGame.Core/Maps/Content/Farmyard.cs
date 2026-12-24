namespace FarmGame.Core.Maps.Content;

/// <summary>A farmyard. It sits on a road node, which is also its position.</summary>
public sealed record Farmyard(FarmyardId Id, string Name, RoadNodeId Node);
