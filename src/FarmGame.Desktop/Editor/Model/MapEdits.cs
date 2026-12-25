using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>Edits on the map as a whole, and deleting a mixed selection.</summary>
public static class MapEdits
{
    public static EditResult Rename(MapDefinition map, string name) =>
        string.IsNullOrWhiteSpace(name) ? EditResult.Refused("The map needs a name.") : EditResult.Done(map with { Name = name.Trim() });

    /// <summary>Sets the scale from two points and the real distance between them.</summary>
    public static EditResult SetScale(MapDefinition map, double distancePx, double distanceMetres)
    {
        if (!(distancePx > 0)) return EditResult.Refused("Pick two different points.");
        if (!(distanceMetres > 0) || !double.IsFinite(distanceMetres)) return EditResult.Refused("The distance must be more than 0 m.");
        return SetMetresPerPixel(map, distanceMetres / distancePx);
    }

    public static EditResult SetMetresPerPixel(MapDefinition map, double metresPerPixel)
    {
        if (!(metresPerPixel > 0) || !double.IsFinite(metresPerPixel))
            return EditResult.Refused("The scale must be more than 0 m per pixel.");
        return EditResult.Done(map with { MetresPerPixel = metresPerPixel });
    }

    /// <summary>Deletes everything in <paramref name="items"/> and whatever needed it. Corners and boundary points delete every point in the same place.</summary>
    public static EditResult Delete(MapDefinition map, FieldLayer layer, IReadOnlyCollection<MapItem> items)
    {
        var positions = items.Select(i => PointEdits.PositionOf(map, i)).OfType<PixelPoint>().ToHashSet();
        map = FieldEdits.Delete(map, items.OfType<FieldItem>().Select(i => i.Field).ToHashSet());
        map = RoadEdits.Delete(map, items.OfType<RoadNodeItem>().Select(i => i.Node).ToHashSet(), items.OfType<RoadSegmentItem>().Select(i => i.Segment).ToHashSet());
        map = EntranceEdits.Delete(map, items.OfType<EntranceItem>().Select(i => i.Entrance).ToHashSet());
        map = BoundaryEdits.Delete(map, items.OfType<BoundaryItem>().Select(i => i.Boundary).ToHashSet());
        map = FarmyardEdits.Delete(map, items.OfType<FarmyardItem>().Select(i => i.Farmyard).ToHashSet());
        return PointEdits.DeleteAt(map, layer, positions);
    }
}
