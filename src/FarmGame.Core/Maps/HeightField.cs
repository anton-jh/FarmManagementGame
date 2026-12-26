using System.Buffers.Binary;
using FarmGame.Core.Maps.Content;

namespace FarmGame.Core.Maps;

/// <summary>
/// Ground heights in metres on a regular grid over the map. Each grid square is two flat triangles, split from its
/// top-left to its bottom-right corner.
/// </summary>
public sealed class HeightField
{
    private readonly float[] _metres;

    public HeightField(int columns, int rows, int spacingPx, float[] metres)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(columns, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(rows, 2);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(spacingPx);
        if (metres.Length != columns * rows) throw new ArgumentException($"Expected {columns * rows} heights, got {metres.Length}.", nameof(metres));
        Columns = columns;
        Rows = rows;
        SpacingPx = spacingPx;
        _metres = metres;
        MinMetres = metres.Min();
        MaxMetres = metres.Max();
    }

    public int Columns { get; }

    public int Rows { get; }

    public int SpacingPx { get; }

    public float MinMetres { get; }

    public float MaxMetres { get; }

    public ReadOnlySpan<float> Metres => _metres;

    /// <summary>The height at a grid point; points outside the grid take the nearest edge's.</summary>
    public float At(int column, int row) => _metres[Math.Clamp(row, 0, Rows - 1) * Columns + Math.Clamp(column, 0, Columns - 1)];

    /// <summary>The height at a map position in pixels.</summary>
    public float HeightAt(double xPx, double yPx)
    {
        var gx = Math.Clamp(xPx / SpacingPx, 0, Columns - 1);
        var gy = Math.Clamp(yPx / SpacingPx, 0, Rows - 1);
        var column = Math.Min((int)gx, Columns - 2);
        var row = Math.Min((int)gy, Rows - 2);
        var tx = (float)(gx - column);
        var ty = (float)(gy - row);
        float near = At(column, row), far = At(column + 1, row + 1);
        if (tx >= ty)
        {
            var corner = At(column + 1, row);
            return near + tx * (corner - near) + ty * (far - corner);
        }
        else
        {
            var corner = At(column, row + 1);
            return near + ty * (corner - near) + tx * (far - corner);
        }
    }

    public static HeightField Flat(int widthPx, int heightPx)
    {
        var spacing = Math.Max(widthPx, heightPx);
        return new HeightField(2, 2, spacing, new float[4]);
    }

    /// <exception cref="InvalidDataException">The data doesn't have one value per grid point; the message is plain words.</exception>
    public static HeightField Decode(HeightSource source, int widthPx, int heightPx, ReadOnlySpan<byte> data)
    {
        int columns = source.Columns(widthPx), rows = source.Rows(heightPx);
        var expected = (long)columns * rows * sizeof(ushort);
        if (data.Length != expected) throw new InvalidDataException($"It should be {expected} bytes for this map, but is {data.Length}.");
        var metres = new float[columns * rows];
        for (var i = 0; i < metres.Length; i++)
            metres[i] = (float)(source.BaseMetres + BinaryPrimitives.ReadUInt16LittleEndian(data[(i * sizeof(ushort))..]) * source.MetresPerUnit);
        return new HeightField(columns, rows, source.SpacingPx, metres);
    }

    /// <summary>The file contents for heights already on the source's grid. Heights outside what the source can hold are an error.</summary>
    public static byte[] Encode(HeightSource source, ReadOnlySpan<float> metres)
    {
        var data = new byte[metres.Length * sizeof(ushort)];
        for (var i = 0; i < metres.Length; i++)
        {
            var units = Math.Round((metres[i] - source.BaseMetres) / source.MetresPerUnit);
            if (!(units >= 0 && units <= ushort.MaxValue))
                throw new ArgumentOutOfRangeException(nameof(metres), metres[i], "The height doesn't fit the source's range.");
            BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(i * sizeof(ushort)), (ushort)units);
        }
        return data;
    }
}
