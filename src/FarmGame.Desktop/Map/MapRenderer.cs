using FarmGame.Desktop.Camera;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Map;

/// <summary>
/// Draws the map imagery. The image is cut into fixed-size GPU tiles (<see cref="MapTileData"/>) so maps larger
/// than the device's maximum texture size work, and only tiles in view are drawn. Owns the tiles' textures.
/// </summary>
public sealed class MapRenderer(IReadOnlyList<MapTile> tiles) : IDisposable
{
    public void Draw(SpriteBatch spriteBatch, Camera2D camera)
    {
        var view = camera.VisibleWorldBounds;
        // Close up, show map pixels as crisp squares (they are the unit of simulation state);
        // far out, filter through the mip chain to avoid shimmering.
        var sampler = camera.Zoom >= 1f ? SamplerState.PointClamp : SamplerState.LinearClamp;

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, sampler, null, null, null, camera.Transform);
        for (var i = 0; i < tiles.Count; i++)
        {
            var b = tiles[i].Bounds;
            if (view.Intersects(b.X, b.Y, b.Width, b.Height))
                spriteBatch.Draw(tiles[i].Texture, b, Color.White);
        }
        spriteBatch.End();
    }

    public void Dispose()
    {
        foreach (var tile in tiles) tile.Texture.Dispose();
    }
}
