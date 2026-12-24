namespace FarmGame.Core.Maps.Content;

/// <summary>A junction or bend of the road network.</summary>
public sealed record RoadNode(RoadNodeId Id, PixelPoint Position);

/// <summary>A straight stretch of road between two nodes.</summary>
public sealed record RoadSegment(RoadSegmentId Id, RoadNodeId From, RoadNodeId To, double WidthMetres);
