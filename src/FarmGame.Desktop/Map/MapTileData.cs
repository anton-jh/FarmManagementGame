using FarmGame.Core.Maps;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Map;

/// <summary>One GPU tile of map imagery.</summary>
public readonly record struct MapTile(Rectangle Bounds, Texture2D Texture);

/// <summary>
/// The pixels of one map tile and its full mip chain, built on the CPU so it can be prepared off the main thread.
/// Only <see cref="Upload"/> touches the graphics device.
/// </summary>
public sealed class MapTileData
{
    /// <summary>Edge length of the GPU textures the image is cut into.</summary>
    public const int TileSizePx = 1024;

    public Rectangle Bounds { get; }

    /// <summary>Level 0 is the tile at full resolution; each next level is half the size, down to 1×1.</summary>
    public IReadOnlyList<Color[]> Levels { get; }

    private MapTileData(Rectangle bounds, IReadOnlyList<Color[]> levels)
    {
        Bounds = bounds;
        Levels = levels;
    }

    /// <summary>The tiles covering a <paramref name="widthPx"/> × <paramref name="heightPx"/> image, row by row.</summary>
    public static IReadOnlyList<Rectangle> TileBounds(int widthPx, int heightPx)
    {
        var tiles = new List<Rectangle>();
        for (var y = 0; y < heightPx; y += TileSizePx)
        for (var x = 0; x < widthPx; x += TileSizePx)
            tiles.Add(new Rectangle(x, y, Math.Min(TileSizePx, widthPx - x), Math.Min(TileSizePx, heightPx - y)));
        return tiles;
    }

    /// <summary>The number of mip levels a mipmapped texture of this size has, as MonoGame counts them.</summary>
    public static int MipLevelCount(int widthPx, int heightPx)
    {
        var levels = 1;
        while (widthPx > 1 || heightPx > 1)
        {
            widthPx = Math.Max(1, widthPx / 2);
            heightPx = Math.Max(1, heightPx / 2);
            levels++;
        }
        return levels;
    }

    public static MapTileData Prepare(RasterImage imagery, Rectangle bounds)
    {
        int w = bounds.Width, h = bounds.Height;
        var level0 = new Color[w * h];
        var src = imagery.Rgba;
        for (var y = 0; y < h; y++)
        {
            var srcRow = ((long)(bounds.Y + y) * imagery.Width + bounds.X) * 4;
            for (var x = 0; x < w; x++)
            {
                var i = srcRow + x * 4;
                level0[y * w + x] = new Color(src[i], src[i + 1], src[i + 2], src[i + 3]);
            }
        }

        var levels = new List<Color[]>(MipLevelCount(w, h)) { level0 };
        var level = level0;
        while (w > 1 || h > 1)
        {
            (level, w, h) = Downsample(level, w, h);
            levels.Add(level);
        }
        return new MapTileData(bounds, levels);
    }

    /// <summary>Creates the texture. Main thread only.</summary>
    public MapTile Upload(GraphicsDevice device)
    {
        var texture = new Texture2D(device, Bounds.Width, Bounds.Height, mipmap: true, SurfaceFormat.Color);
        if (texture.LevelCount != Levels.Count)
        {
            texture.Dispose();
            throw new InvalidOperationException($"Tile {Bounds} has {Levels.Count} mip levels; the texture expects {texture.LevelCount}.");
        }
        for (var mip = 0; mip < Levels.Count; mip++) texture.SetData(mip, null, Levels[mip], 0, Levels[mip].Length);
        return new MapTile(Bounds, texture);
    }

    /// <summary>2×2 box filter; odd edges clamp.</summary>
    private static (Color[] Pixels, int Width, int Height) Downsample(Color[] src, int w, int h)
    {
        var nw = Math.Max(1, w / 2);
        var nh = Math.Max(1, h / 2);
        var dst = new Color[nw * nh];
        for (var y = 0; y < nh; y++)
        {
            var y0 = Math.Min(y * 2, h - 1);
            var y1 = Math.Min(y * 2 + 1, h - 1);
            for (var x = 0; x < nw; x++)
            {
                var x0 = Math.Min(x * 2, w - 1);
                var x1 = Math.Min(x * 2 + 1, w - 1);
                Color a = src[y0 * w + x0], b = src[y0 * w + x1], c = src[y1 * w + x0], d = src[y1 * w + x1];
                dst[y * nw + x] = new Color(
                    (a.R + b.R + c.R + d.R + 2) / 4,
                    (a.G + b.G + c.G + d.G + 2) / 4,
                    (a.B + b.B + c.B + d.B + 2) / 4,
                    (a.A + b.A + c.A + d.A + 2) / 4);
            }
        }
        return (dst, nw, nh);
    }
}
