using FarmGame.Core.Maps.Content;

namespace FarmGame.Desktop.Editor.Model;

/// <summary>New IDs: one more than the highest in use.</summary>
public static class NextId
{
    public static TId After<T, TId>(IEnumerable<T> items, Func<T, TId> id) where TId : struct, IMapId<TId> =>
        TId.FromValue(items.Select(item => id(item).Value).DefaultIfEmpty(0).Max() + 1);
}
