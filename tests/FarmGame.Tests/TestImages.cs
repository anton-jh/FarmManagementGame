using System.Buffers.Binary;

namespace FarmGame.Tests;

/// <summary>Writes small test images without an image encoder.</summary>
public static class TestImages
{
    /// <summary>Writes an uncompressed 24-bit BMP; <paramref name="colour"/> gives each pixel's R, G, B.</summary>
    public static void WriteBmp(string path, int width, int height, Func<int, int, (byte R, byte G, byte B)> colour)
    {
        var rowBytes = (width * 3 + 3) / 4 * 4;
        var pixelBytes = rowBytes * height;
        var bytes = new byte[54 + pixelBytes];

        "BM"u8.CopyTo(bytes);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(2), bytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(10), 54); // pixel data offset
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(14), 40); // BITMAPINFOHEADER size
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(18), width);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(22), height); // positive: bottom row first
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(26), 1); // planes
        BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(28), 24); // bits per pixel
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(34), pixelBytes);

        for (var y = 0; y < height; y++)
        {
            var row = 54 + (height - 1 - y) * rowBytes;
            for (var x = 0; x < width; x++)
            {
                var (r, g, b) = colour(x, y);
                bytes[row + x * 3] = b;
                bytes[row + x * 3 + 1] = g;
                bytes[row + x * 3 + 2] = r;
            }
        }
        File.WriteAllBytes(path, bytes);
    }

    /// <summary>Writes a map folder (<c>map.json</c> and a BMP) and returns the definition path.</summary>
    public static string WriteMap(string folder, string name, int width, int height)
    {
        Directory.CreateDirectory(folder);
        WriteBmp(Path.Combine(folder, "map.bmp"), width, height, (x, y) => ((byte)x, (byte)y, 0));
        var definitionPath = Path.Combine(folder, "map.json");
        File.WriteAllText(definitionPath, new Core.Maps.MapDefinition { Name = name, Image = "map.bmp" }.ToJson());
        return definitionPath;
    }
}
