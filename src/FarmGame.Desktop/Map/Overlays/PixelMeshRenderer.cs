using FarmGame.Desktop.Camera;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Map.Overlays;

/// <summary>Draws <see cref="PixelMesh"/>es in map space, translucent over the imagery.</summary>
public sealed class PixelMeshRenderer(GraphicsDevice device) : IDisposable
{
    private readonly BasicEffect _effect = new(device) { VertexColorEnabled = true, TextureEnabled = false, LightingEnabled = false };

    public void Draw(Camera2D camera, IReadOnlyList<PixelMesh> meshes)
    {
        if (meshes.Count == 0) return;
        _effect.World = camera.Transform;
        _effect.View = Matrix.Identity;
        _effect.Projection = Matrix.CreateOrthographicOffCenter(0, camera.ViewportSizePx.X, camera.ViewportSizePx.Y, 0, 0, 1);

        device.BlendState = BlendState.AlphaBlend;
        device.DepthStencilState = DepthStencilState.None;
        device.RasterizerState = RasterizerState.CullNone;
        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            for (var i = 0; i < meshes.Count; i++) meshes[i].DrawTriangles(device);
        }
        device.SetVertexBuffer(null);
    }

    public void Dispose() => _effect.Dispose();
}
