using System.Runtime.InteropServices;
using FarmGame.Core.Maps.Geometry;

namespace FarmGame.Core.Ground;

/// <summary>
/// The ground cover of every map pixel. Also counts changes per square tile, so a view can tell which parts to
/// redraw without comparing pixels; the counts aren't part of the simulation's state.
/// </summary>
public sealed class GroundLayer
{
    public const int TileSizePx = 256;

    private readonly GroundCover[] _cells;
    private readonly int[] _tileRevisions;

    public GroundLayer(int widthPx, int heightPx)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(widthPx);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(heightPx);
        WidthPx = widthPx;
        HeightPx = heightPx;
        TileColumns = (widthPx + TileSizePx - 1) / TileSizePx;
        TileRows = (heightPx + TileSizePx - 1) / TileSizePx;
        _cells = new GroundCover[widthPx * heightPx];
        _tileRevisions = new int[TileColumns * TileRows];
    }

    /// <param name="cells">Every pixel's cover, row by row.</param>
    /// <exception cref="InvalidDataException">The data doesn't have one cover for each pixel.</exception>
    internal GroundLayer(int widthPx, int heightPx, ReadOnlySpan<byte> cells)
        : this(widthPx, heightPx)
    {
        if (cells.Length != _cells.Length) throw new InvalidDataException($"The ground should have {_cells.Length} pixels, but has {cells.Length}.");
        if (cells.ContainsAnyExceptInRange((byte)GroundCover.Unfarmed, (byte)GroundCover.RipeCrop)) throw new InvalidDataException("The ground has a cover there is none of.");
        cells.CopyTo(MemoryMarshal.AsBytes(_cells.AsSpan()));
    }

    private GroundLayer(GroundLayer other)
        : this(other.WidthPx, other.HeightPx) => other._cells.CopyTo(_cells, 0);

    /// <summary>A copy that can change by itself.</summary>
    internal GroundLayer Copy() => new(this);

    public int WidthPx { get; }

    public int HeightPx { get; }

    public int TileColumns { get; }

    public int TileRows { get; }

    /// <summary>Every pixel, row by row.</summary>
    public ReadOnlySpan<GroundCover> Cells => _cells;

    public GroundCover this[int x, int y] => _cells[y * WidthPx + x];

    /// <summary>Goes up whenever a pixel in the tile, or right beside it, is written. Views blend across tile edges, so they need those too.</summary>
    public int TileRevision(int column, int row) => _tileRevisions[row * TileColumns + column];

    /// <summary>Sets pixels given as indexes into <see cref="Cells"/>.</summary>
    internal void Set(ReadOnlySpan<int> cells, GroundCover cover)
    {
        foreach (var cell in cells) Set(cell, cover);
    }

    /// <summary>Turns every pixel's cover into another one.</summary>
    /// <param name="cells">Indexes into <see cref="Cells"/>.</param>
    /// <param name="becomes">What each cover becomes, indexed by cover.</param>
    internal void Change(ReadOnlySpan<int> cells, ReadOnlySpan<GroundCover> becomes)
    {
        foreach (var cell in cells) Set(cell, becomes[(int)_cells[cell]]);
    }

    private void Set(int cell, GroundCover cover)
    {
        _cells[cell] = cover;
        var (y, x) = Math.DivRem(cell, WidthPx);
        int column = x / TileSizePx, row = y / TileSizePx;
        int left = x - column * TileSizePx, top = y - row * TileSizePx;
        if (left is 0 or TileSizePx - 1 || top is 0 or TileSizePx - 1) TouchTilesAround(x, y);
        else _tileRevisions[row * TileColumns + column]++;
    }

    /// <summary>Counts how many of the pixels have each cover, indexed by cover.</summary>
    public void CountCovers(PixelSpans pixels, Span<int> counts)
    {
        counts.Clear();
        for (var y = pixels.Top; y < pixels.Bottom; y++)
        {
            var row = pixels.Row(y);
            for (var i = 0; i < row.Length; i += 2)
                foreach (var cover in _cells.AsSpan(y * WidthPx + row[i], row[i + 1] - row[i]))
                    counts[(int)cover]++;
        }
    }

    private void TouchTilesAround(int x, int y)
    {
        for (var row = Math.Max(0, y - 1) / TileSizePx; row <= Math.Min(HeightPx - 1, y + 1) / TileSizePx; row++)
        for (var column = Math.Max(0, x - 1) / TileSizePx; column <= Math.Min(WidthPx - 1, x + 1) / TileSizePx; column++)
            _tileRevisions[row * TileColumns + column]++;
    }

    /// <summary>A hash of every pixel's cover (FNV-1a), for comparing runs.</summary>
    public ulong StateHash()
    {
        var hash = 14695981039346656037UL;
        foreach (var cell in _cells) hash = (hash ^ (byte)cell) * 1099511628211UL;
        return hash;
    }
}
