using FarmGame.Core.Collections;
using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>Edits on boundaries. Their points are moved and deleted through <see cref="PointEdits"/>.</summary>
public static class BoundaryEdits
{
    public static EditResult Add(MapDefinition map, IReadOnlyList<PixelPoint> points)
    {
        var line = points.Where((p, i) => i == 0 || p != points[i - 1]).ToValueList();
        if (line.Count < 2) return EditResult.Refused("A boundary needs at least two points.");
        var id = NextId.After(map.Boundaries, b => b.Id);
        return EditResult.Done(map with { Boundaries = map.Boundaries.Add(new Boundary(id, line)) }, new BoundaryItem(id));
    }

    public static MapDefinition Delete(MapDefinition map, IReadOnlyCollection<BoundaryId> ids) =>
        map with { Boundaries = map.Boundaries.Where(b => !ids.Contains(b.Id)).ToValueList() };
}
