using FarmGame.Core.Maps.Geometry;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace FarmGame.Desktop.Map.Overlays;

/// <summary>
/// A set of map pixels as a GPU triangle mesh in one colour: the runs merged into rectangles, built once and drawn
/// in a few calls. Shows exactly the pixels, at any zoom. Draw with <see cref="PixelMeshRenderer"/>.
/// </summary>
public sealed class PixelMesh : IDisposable
{
    /// <summary>Keeps every buffer within the smallest vertex limits MonoGame's graphics profiles allow.</summary>
    private const int MaxVerticesPerBuffer = 65_532;

    private readonly List<(VertexBuffer Buffer, int Triangles)> _buffers = [];

    public PixelMesh(GraphicsDevice device, PixelSpans pixels, Color colour)
    {
        Pixels = pixels;
        var rectangles = Rectangles(pixels);
        var vertices = new VertexPositionColor[rectangles.Count * 6];
        var v = 0;
        foreach (var r in rectangles)
        {
            Vector3 tl = new(r.Left, r.Top, 0), tr = new(r.Right, r.Top, 0), bl = new(r.Left, r.Bottom, 0), br = new(r.Right, r.Bottom, 0);
            vertices[v++] = new(tl, colour);
            vertices[v++] = new(tr, colour);
            vertices[v++] = new(bl, colour);
            vertices[v++] = new(tr, colour);
            vertices[v++] = new(br, colour);
            vertices[v++] = new(bl, colour);
        }

        for (var start = 0; start < vertices.Length; start += MaxVerticesPerBuffer)
        {
            var count = Math.Min(MaxVerticesPerBuffer, vertices.Length - start);
            var buffer = new VertexBuffer(device, VertexPositionColor.VertexDeclaration, count, BufferUsage.WriteOnly);
            buffer.SetData(vertices, start, count);
            _buffers.Add((buffer, count / 3));
        }
    }

    public PixelSpans Pixels { get; }

    /// <summary>Draws the triangles; the caller has set up the effect (<see cref="PixelMeshRenderer"/>).</summary>
    internal void DrawTriangles(GraphicsDevice device)
    {
        foreach (var (buffer, triangles) in _buffers)
        {
            device.SetVertexBuffer(buffer);
            device.DrawPrimitives(PrimitiveType.TriangleList, 0, triangles);
        }
    }

    public void Dispose()
    {
        foreach (var (buffer, _) in _buffers) buffer.Dispose();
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
