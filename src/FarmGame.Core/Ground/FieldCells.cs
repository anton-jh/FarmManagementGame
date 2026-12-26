using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Core.Ground;

internal static class FieldCells
{
    /// <summary>The pixels as indexes into <see cref="GroundLayer.Cells"/>, in map order.</summary>
    public static int[] Of(PixelSpans pixels, int mapWidthPx)
    {
        var cells = new int[pixels.PixelCount];
        var next = 0;
        for (var y = pixels.Top; y < pixels.Bottom; y++)
        {
            var row = pixels.Row(y);
            for (var i = 0; i < row.Length; i += 2)
            for (var x = row[i]; x < row[i + 1]; x++)
                cells[next++] = y * mapWidthPx + x;
        }
        return cells;
    }
}
