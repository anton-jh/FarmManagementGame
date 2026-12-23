using FarmGame.Core.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Rendering;

/// <summary>
/// Draws the map imagery. The image is cut into fixed-size GPU tiles so maps larger than the
/// device's maximum texture size work, and only tiles in view are drawn. Each tile carries a
/// CPU-built mip chain so the map stays smooth when zoomed far out.
/// </summary>
public sealed class MapRenderer : IDisposable
{
    /// <summary>1024 keeps every tile within the Reach profile's 2048 limit with margin.</summary>
    public const int TileSize = 1024;

    private readonly Tile[] _tiles;

    public int TileCount => _tiles.Length;

    public MapRenderer(GraphicsDevice device, RasterImage imagery)
    {
        var tilesX = (imagery.Width + TileSize - 1) / TileSize;
        var tilesY = (imagery.Height + TileSize - 1) / TileSize;
        _tiles = new Tile[tilesX * tilesY];

        for (var ty = 0; ty < tilesY; ty++)
        for (var tx = 0; tx < tilesX; tx++)
        {
            var x = tx * TileSize;
            var y = ty * TileSize;
            var w = Math.Min(TileSize, imagery.Width - x);
            var h = Math.Min(TileSize, imagery.Height - y);
            _tiles[ty * tilesX + tx] = new Tile(new Rectangle(x, y, w, h), CreateTexture(device, imagery, x, y, w, h));
        }
    }

    public void Draw(SpriteBatch spriteBatch, Camera2D camera)
    {
        var view = camera.VisibleWorldBounds;
        // Close up, show map pixels as crisp squares (they are the unit of simulation state);
        // far out, filter through the mip chain to avoid shimmering.
        var sampler = camera.Zoom >= 1f ? SamplerState.PointClamp : SamplerState.LinearClamp;

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, sampler, null, null, null, camera.Transform);
        foreach (var tile in _tiles)
        {
            var b = tile.Bounds;
            if (view.Intersects(b.X, b.Y, b.Width, b.Height))
                spriteBatch.Draw(tile.Texture, b, Color.White);
        }
        spriteBatch.End();
    }

    public void Dispose()
    {
        foreach (var tile in _tiles) tile.Texture.Dispose();
    }

    private static Texture2D CreateTexture(GraphicsDevice device, RasterImage imagery, int x0, int y0, int w, int h)
    {
        var level0 = new Color[w * h];
        var src = imagery.Rgba;
        for (var y = 0; y < h; y++)
        {
            var srcRow = ((y0 + y) * imagery.Width + x0) * 4;
            for (var x = 0; x < w; x++)
            {
                var i = srcRow + x * 4;
                level0[y * w + x] = new Color(src[i], src[i + 1], src[i + 2], src[i + 3]);
            }
        }

        var texture = new Texture2D(device, w, h, mipmap: true, SurfaceFormat.Color);
        texture.SetData(0, null, level0, 0, level0.Length);

        var level = level0;
        int lw = w, lh = h;
        for (var mip = 1; mip < texture.LevelCount; mip++)
        {
            (level, lw, lh) = Downsample(level, lw, lh);
            texture.SetData(mip, null, level, 0, level.Length);
        }
        return texture;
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

    private readonly record struct Tile(Rectangle Bounds, Texture2D Texture);
}
