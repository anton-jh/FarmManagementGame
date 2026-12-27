namespace FarmGame.Core.Maps.Geometry;

/// <summary>
/// A set of map pixels stored as horizontal runs, row by row: compact for map-sized areas and quick to walk.
/// Each run is <c>[Start, End)</c>; runs in a row are sorted, don't overlap and don't touch. Immutable, and
/// compared by the pixels it holds.
/// </summary>
public sealed class PixelSpans : IEquatable<PixelSpans>
{
    public static PixelSpans Empty { get; } = new(0, [0], []);

    // Rows Top .. Top + RowCount - 1. Row r's runs are _ends/_starts[_rowStart[r] .. _rowStart[r + 1]).
    private readonly int[] _rowStart;
    private readonly int[] _xs; // start, end, start, end, ...

    private PixelSpans(int top, int[] rowStart, int[] xs)
    {
        Top = top;
        _rowStart = rowStart;
        _xs = xs;
        long count = 0;
        var left = int.MaxValue;
        var right = int.MinValue;
        for (var i = 0; i < xs.Length; i += 2)
        {
            count += xs[i + 1] - xs[i];
            left = Math.Min(left, xs[i]);
            right = Math.Max(right, xs[i + 1]);
        }
        PixelCount = count;
        Left = count == 0 ? 0 : left;
        Right = count == 0 ? 0 : right;
    }

    public int Top { get; }

    public int RowCount => _rowStart.Length - 1;

    /// <summary>One past the last row.</summary>
    public int Bottom => Top + RowCount;

    /// <summary>Leftmost pixel column of any run.</summary>
    public int Left { get; }

    /// <summary>One past the rightmost pixel column of any run.</summary>
    public int Right { get; }

    public long PixelCount { get; }

    public bool IsEmpty => PixelCount == 0;

    /// <summary>The runs of row <paramref name="y"/> as start, end pairs; empty outside the rows held.</summary>
    public ReadOnlySpan<int> Row(int y)
    {
        var r = y - Top;
        if (r < 0 || r >= RowCount) return [];
        return _xs.AsSpan(_rowStart[r] * 2, (_rowStart[r + 1] - _rowStart[r]) * 2);
    }

    public bool Contains(int x, int y)
    {
        var row = Row(y);
        int lo = 0, hi = row.Length / 2 - 1;
        while (lo <= hi)
        {
            var mid = (lo + hi) / 2;
            if (x < row[mid * 2]) hi = mid - 1;
            else if (x >= row[mid * 2 + 1]) lo = mid + 1;
            else return true;
        }
        return false;
    }

    /// <summary>
    /// Distance from a point to the nearest edge of the pixels, approximated as the distance to the nearest pixel
    /// centre less half a pixel; 0 inside. Infinite for an empty set.
    /// </summary>
    public double DistanceTo(double x, double y)
    {
        var best = double.PositiveInfinity;
        for (var row = Top; row < Bottom; row++)
        {
            var dy = row + 0.5 - y;
            if (dy * dy >= best) continue;
            var runs = Row(row);
            for (var i = 0; i < runs.Length; i += 2)
            {
                var dx = Math.Clamp(x, runs[i] + 0.5, runs[i + 1] - 0.5) - x;
                best = Math.Min(best, dx * dx + dy * dy);
            }
        }
        return Math.Max(0, Math.Sqrt(best) - 0.5);
    }

    /// <summary>The pixel whose centre is nearest to a point; the first in map order when several are.</summary>
    public (int X, int Y) NearestPixel(double x, double y)
    {
        if (IsEmpty) throw new InvalidOperationException("There are no pixels.");
        var best = double.PositiveInfinity;
        (int, int) nearest = default;
        for (var row = Top; row < Bottom; row++)
        {
            var dy = row + 0.5 - y;
            if (dy * dy >= best) continue;
            var runs = Row(row);
            for (var i = 0; i < runs.Length; i += 2)
            {
                var column = Math.Clamp((int)Math.Floor(x), runs[i], runs[i + 1] - 1);
                var dx = column + 0.5 - x;
                if (dx * dx + dy * dy >= best) continue;
                best = dx * dx + dy * dy;
                nearest = (column, row);
            }
        }
        return nearest;
    }

    /// <summary>Same pixels. Sets are stored in one canonical form (no empty rows at either end, runs merged), so the arrays compare directly.</summary>
    public bool Equals(PixelSpans? other) =>
        other is not null && (ReferenceEquals(this, other) ||
                              (PixelCount == other.PixelCount && (IsEmpty || Top == other.Top) &&
                               _rowStart.AsSpan().SequenceEqual(other._rowStart) && _xs.AsSpan().SequenceEqual(other._xs)));

    public override bool Equals(object? obj) => Equals(obj as PixelSpans);

    public override int GetHashCode() => HashCode.Combine(IsEmpty ? 0 : Top, PixelCount, RowCount);

    /// <summary>Pixels in this set and not in <paramref name="other"/>.</summary>
    public PixelSpans Except(PixelSpans other) => Combine(this, other, static (a, b) => a && !b);

    public PixelSpans Union(PixelSpans other) => Combine(this, other, static (a, b) => a || b);

    public PixelSpans Intersect(PixelSpans other) => Combine(this, other, static (a, b) => a && b);

    private static PixelSpans Combine(PixelSpans a, PixelSpans b, Func<bool, bool, bool> keep)
    {
        if (a.IsEmpty && b.IsEmpty) return Empty;
        var top = a.IsEmpty ? b.Top : b.IsEmpty ? a.Top : Math.Min(a.Top, b.Top);
        var bottom = a.IsEmpty ? b.Bottom : b.IsEmpty ? a.Bottom : Math.Max(a.Bottom, b.Bottom);
        var builder = new Builder(top);
        var row = new List<int>();
        for (var y = top; y < bottom; y++)
        {
            row.Clear();
            CombineRow(a.Row(y), b.Row(y), keep, row);
            builder.AddRow(y, row);
        }
        return builder.Build();
    }

    /// <summary>Sweeps both rows' run edges left to right, keeping the stretches where <paramref name="keep"/> holds.</summary>
    internal static void CombineRow(ReadOnlySpan<int> a, ReadOnlySpan<int> b, Func<bool, bool, bool> keep, List<int> output)
    {
        int ia = 0, ib = 0;
        bool inA = false, inB = false, inOut = false;
        while (ia < a.Length || ib < b.Length)
        {
            var x = Math.Min(ia < a.Length ? a[ia] : int.MaxValue, ib < b.Length ? b[ib] : int.MaxValue);
            while (ia < a.Length && a[ia] == x) { inA = !inA; ia++; }
            while (ib < b.Length && b[ib] == x) { inB = !inB; ib++; }
            var now = keep(inA, inB);
            if (now == inOut) continue;
            output.Add(x);
            inOut = now;
        }
    }

    /// <summary>Builds a set row by row, top to bottom.</summary>
    /// <summary>The pixels left after taking some of them away.</summary>
    /// <param name="cells">Pixels as indexes into a map this wide, row by row.</param>
    public PixelSpans Without(ReadOnlySpan<int> cells, int mapWidthPx)
    {
        var width = Right - Left;
        var isTaken = new bool[width * (Bottom - Top)];
        foreach (var cell in cells)
        {
            var (y, x) = Math.DivRem(cell, mapWidthPx);
            isTaken[(y - Top) * width + x - Left] = true;
        }
        var builder = new Builder(Top);
        var runs = new List<int>();
        for (var y = Top; y < Bottom; y++)
        {
            runs.Clear();
            var row = Row(y);
            for (var i = 0; i < row.Length; i += 2)
            {
                var isInRun = false;
                for (var x = row[i]; x < row[i + 1]; x++)
                {
                    if (isTaken[(y - Top) * width + x - Left] != isInRun) continue;
                    runs.Add(x);
                    isInRun = !isInRun;
                }
                if (isInRun) runs.Add(row[i + 1]);
            }
            builder.AddRow(y, runs);
        }
        return builder.Build();
    }

    public sealed class Builder(int top)
    {
        private readonly List<int> _rowStart = [0];
        private readonly List<int> _xs = [];
        private int _nextRow = top;
        private int _top = top;
        private bool _started;

        /// <summary>Adds row <paramref name="y"/> from start, end pairs. Runs must be sorted and not overlap; touching runs are merged; empty runs are dropped.</summary>
        public void AddRow(int y, IReadOnlyList<int> startEndPairs)
        {
            if (startEndPairs.Count % 2 != 0) throw new ArgumentException("Runs come as start, end pairs.", nameof(startEndPairs));
            if (!_started)
            {
                // Leading empty rows aren't stored.
                if (startEndPairs.Count == 0) return;
                _top = _nextRow = y;
                _started = true;
            }
            if (y < _nextRow) throw new ArgumentException($"Row {y} comes after row {_nextRow - 1}.", nameof(y));
            while (_nextRow < y)
            {
                _rowStart.Add(_rowStart[^1]);
                _nextRow++;
            }

            var lastEnd = int.MinValue;
            var runs = 0;
            for (var i = 0; i < startEndPairs.Count; i += 2)
            {
                int start = startEndPairs[i], end = startEndPairs[i + 1];
                if (end <= start) continue;
                if (start < lastEnd) throw new ArgumentException($"Runs in row {y} overlap or aren't sorted.", nameof(startEndPairs));
                if (start == lastEnd)
                {
                    _xs[^1] = end;
                }
                else
                {
                    _xs.Add(start);
                    _xs.Add(end);
                    runs++;
                }
                lastEnd = end;
            }
            _rowStart.Add(_rowStart[^1] + runs);
            _nextRow = y + 1;
        }

        public PixelSpans Build()
        {
            if (!_started) return Empty;
            // Trailing empty rows aren't stored.
            var rowStart = _rowStart.ToList();
            while (rowStart.Count > 1 && rowStart[^1] == rowStart[^2]) rowStart.RemoveAt(rowStart.Count - 1);
            return new PixelSpans(_top, [.. rowStart], [.. _xs]);
        }
    }
}
