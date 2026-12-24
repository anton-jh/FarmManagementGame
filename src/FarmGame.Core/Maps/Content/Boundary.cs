using FarmGame.Core.Collections;

namespace FarmGame.Core.Maps.Content;

/// <summary>
/// A line vehicles can't cross, such as a hedge, ditch or fence. It matters where access would otherwise be
/// implied: along an edge two fields share, and where a road runs inside a field.
/// </summary>
/// <param name="Points">An open line of at least 2 corners.</param>
public sealed record Boundary(BoundaryId Id, ValueList<PixelPoint> Points);
