namespace FarmGame.Core.Maps.Content;

/// <summary>
/// Where a map's ground heights are stored and how to read them. The file holds unsigned 16-bit little-endian values,
/// row by row from the top-left, one every <paramref name="SpacingPx"/> pixels, with the first on the map's corner and
/// enough of them to reach or pass the far edges. A value v is <c>BaseMetres + v × MetresPerUnit</c>.
/// </summary>
/// <param name="File">Path relative to the definition file.</param>
public sealed record HeightSource(string File, int SpacingPx, double BaseMetres, double MetresPerUnit)
{
    public int Columns(int widthPx) => SamplesAlong(widthPx);

    public int Rows(int heightPx) => SamplesAlong(heightPx);

    private int SamplesAlong(int lengthPx) => (lengthPx + SpacingPx - 1) / SpacingPx + 1;
}
