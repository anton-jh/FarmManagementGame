using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>Something on the map the editor can select. Positions in lists are only valid for the map they were taken from.</summary>
public abstract record MapItem
{
    /// <summary>The item is still there in <paramref name="map"/>, for keeping a selection across undo and redo.</summary>
    public abstract bool ExistsIn(MapDefinition map);
}

public sealed record FieldItem(FieldId Field) : MapItem
{
    public override bool ExistsIn(MapDefinition map) => map.Fields.Any(f => f.Id == Field);
}

/// <param name="Ring">0 for the part's outer ring, 1 and up for its islands.</param>
public sealed record CornerItem(FieldId Field, int Part, int Ring, int Index) : MapItem
{
    public override bool ExistsIn(MapDefinition map) => TryGetPosition(map) is not null;

    public PixelPoint? TryGetPosition(MapDefinition map)
    {
        // Index loop: called every frame for the selection.
        for (var f = 0; f < map.Fields.Count; f++)
        {
            var field = map.Fields[f];
            if (field.Id != Field) continue;
            if (Part >= field.Parts.Count) return null;
            var part = field.Parts[Part];
            if (Ring > part.Islands.Count) return null;
            var ring = Ring == 0 ? part.Outer : part.Islands[Ring - 1];
            return Index < ring.Count ? ring[Index] : null;
        }
        return null;
    }
}

public sealed record RoadNodeItem(RoadNodeId Node) : MapItem
{
    public override bool ExistsIn(MapDefinition map) => map.RoadNodes.Any(n => n.Id == Node);
}

public sealed record RoadSegmentItem(RoadSegmentId Segment) : MapItem
{
    public override bool ExistsIn(MapDefinition map) => map.RoadSegments.Any(s => s.Id == Segment);
}

public sealed record EntranceItem(EntranceId Entrance) : MapItem
{
    public override bool ExistsIn(MapDefinition map) => map.Entrances.Any(e => e.Id == Entrance);
}

public sealed record BoundaryItem(BoundaryId Boundary) : MapItem
{
    public override bool ExistsIn(MapDefinition map) => map.Boundaries.Any(b => b.Id == Boundary);
}

public sealed record BoundaryPointItem(BoundaryId Boundary, int Index) : MapItem
{
    public override bool ExistsIn(MapDefinition map) => TryGetPosition(map) is not null;

    public PixelPoint? TryGetPosition(MapDefinition map)
    {
        // Index loop: called every frame for the selection.
        for (var b = 0; b < map.Boundaries.Count; b++)
            if (map.Boundaries[b] is var boundary && boundary.Id == Boundary)
                return Index < boundary.Points.Count ? boundary.Points[Index] : null;
        return null;
    }
}

public sealed record FarmyardItem(FarmyardId Farmyard) : MapItem
{
    public override bool ExistsIn(MapDefinition map) => map.Farmyards.Any(y => y.Id == Farmyard);
}
