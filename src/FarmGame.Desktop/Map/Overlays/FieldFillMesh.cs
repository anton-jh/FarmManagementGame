using FarmGame.Core.Maps;
using FarmGame.Core.Maps.Geometry;
using FarmGame.Desktop.Camera;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Map.Overlays;

/// <summary>
/// The fields' pixels as a GPU triangle mesh: each field's pixel runs merged into rectangles, built once and
/// drawn in a few calls. Shows exactly the pixels each field covers, at any zoom.
/// </summary>
public sealed class FieldFillMesh : IDisposable
{
    /// <summary>Keeps every buffer within the smallest vertex limits MonoGame's graphics profiles allow.</summary>
    private const int MaxVerticesPerBuffer = 65_532;

    private readonly List<(VertexBuffer Buffer, int Triangles)> _buffers = [];
    private readonly BasicEffect _effect;

    public FieldFillMesh(GraphicsDevice device, FieldLayer fields)
    {
        _effect = new BasicEffect(device) { VertexColorEnabled = true, TextureEnabled = false, LightingEnabled = false };

        var vertices = new List<VertexPositionColor>();
        for (var i = 0; i < fields.Fields.Count; i++)
        {
            var colour = OverlayStyle.FieldFillColours[i % OverlayStyle.FieldFillColours.Length];
            foreach (var r in Rectangles(fields.Fields[i].Pixels))
            {
                Vector3 tl = new(r.Left, r.Top, 0), tr = new(r.Right, r.Top, 0), bl = new(r.Left, r.Bottom, 0), br = new(r.Right, r.Bottom, 0);
                vertices.Add(new(tl, colour));
                vertices.Add(new(tr, colour));
                vertices.Add(new(bl, colour));
                vertices.Add(new(tr, colour));
                vertices.Add(new(br, colour));
                vertices.Add(new(bl, colour));
            }
        }

        var all = vertices.ToArray();
        for (var start = 0; start < all.Length; start += MaxVerticesPerBuffer)
        {
            var count = Math.Min(MaxVerticesPerBuffer, all.Length - start);
            var buffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, count, BufferUsage.WriteOnly);
            buffer.SetData(all, start, count);
            _buffers.Add((buffer, count / 3));
        }
    }

    public void Draw(GraphicsDevice device, Camera2D camera)
    {
        if (_buffers.Count == 0) return;
        _effect.World = camera.Transform;
        _effect.View = Matrix.Identity;
        _effect.Projection = Matrix.CreateOrthographicOffCenter(0, camera.ViewportSizePx.X, camera.ViewportSizePx.Y, 0, 0, 1);

        device.BlendState = BlendState.AlphaBlend;
        device.DepthStencilState = DepthStencilState.None;
        device.RasterizerState = RasterizerState.CullNone;
        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            foreach (var (buffer, triangles) in _buffers)
            {
                device.SetVertexBuffer(buffer);
                device.DrawPrimitives(PrimitiveType.TriangleList, 0, triangles);
            }
        }
        device.SetVertexBuffer(null);
    }

    public void Dispose()
    {
        foreach (var (buffer, _) in _buffers) buffer.Dispose();
        _effect.Dispose();
    }

    /// <summary>Covers the pixels exactly with rectangles: runs that repeat unchanged on the rows below become one rectangle.</summary>
    public static List<Rectangle> Rectangles(PixelSpans pixels)
    {
        var result = new List<Rectangle>();
        var open = new List<(int Start, int End, int Top)>();
        var next = new List<(int Start, int End, int Top)>();
        for (var y = pixels.Top; y <= pixels.Bottom; y++)
        {
            var runs = pixels.Row(y); // empty past the last row, which closes everything still open
            next.Clear();
            int i = 0, j = 0;
            while (i < open.Count || j < runs.Length)
            {
                if (j >= runs.Length || (i < open.Count && open[i].Start < runs[j]))
                {
                    Close(open[i++], y);
                }
                else if (i >= open.Count || runs[j] < open[i].Start)
                {
                    next.Add((runs[j], runs[j + 1], y));
                    j += 2;
                }
                else
                {
                    if (open[i].End == runs[j + 1]) next.Add(open[i]);
                    else
                    {
                        Close(open[i], y);
                        next.Add((runs[j], runs[j + 1], y));
                    }
                    i++;
                    j += 2;
                }
            }
            (open, next) = (next, open);
        }
        return result;

        void Close((int Start, int End, int Top) rect, int bottom) =>
            result.Add(new Rectangle(rect.Start, rect.Top, rect.End - rect.Start, bottom - rect.Top));
    }
}
