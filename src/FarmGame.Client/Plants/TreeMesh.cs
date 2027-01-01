using Godot;

namespace FarmGame.Client.Plants;

/// <summary>
/// Builds the meshes of trees. Every corner has a place for when its tree is near and one for when it is far, and the
/// shader moves between them.
/// </summary>
public sealed class TreeMesh
{
    /// <summary>How bright the core is behind its leaves, compared with without them.</summary>
    private const float CoreLight = 0.5f;

    private readonly List<Vector3> _near = [];
    private readonly List<float> _far = [];
    private readonly List<Vector3> _normals = [];
    private readonly List<Color> _colours = [];
    private readonly List<Vector2> _corners = [];
    private readonly List<Vector2> _details = [];
    private readonly List<int> _indices = [];

    /// <summary>An upright stem without ends.</summary>
    public void Trunk(float height, float radius, float topRadius, Color colour)
    {
        const int sides = 6;
        var first = _near.Count;
        for (var i = 0; i <= sides; i++)
        {
            var outward = Vector3.Right.Rotated(Vector3.Up, Mathf.Tau * i / sides);
            foreach (var at in (ReadOnlySpan<Vector3>)[outward * radius + Vector3.Down, outward * topRadius + Vector3.Up * height])
                Add(at, at, outward, colour, Vector2.Zero, 1, 0);
            if (i > 0) Face(first + 2 * i - 2, first + 2 * i - 1, first + 2 * i + 1, first + 2 * i);
        }
    }

    /// <summary>The inside of a part of a crown: an uneven round shape, lighter towards the top of the crown.</summary>
    /// <param name="nearShare">How large it is behind the leaves, compared with without them.</param>
    public void Core(Lobe lobe, Crown crown, int sides, int rings, float nearShare, Random random)
    {
        var first = _near.Count;
        for (var ring = 0; ring <= rings; ring++)
        {
            var (sin, cos) = MathF.SinCos(MathF.PI * ring / rings);
            var firstUneven = Uneven();
            for (var i = 0; i <= sides; i++)
            {
                // The last corner of a ring is the first one again. The ends are a single point.
                var uneven = ring == 0 || ring == rings ? 1 : i == 0 || i == sides ? firstUneven : Uneven();
                var outward = Vector3.Right.Rotated(Vector3.Up, Mathf.Tau * (i + ring * 0.5f) / sides) * sin + Vector3.Down * cos;
                var at = lobe.Centre + outward * lobe.Radius * uneven;
                Add(lobe.Centre + (at - lobe.Centre) * nearShare, at, crown.NormalAt(at), crown.ColourAt(at), Vector2.Zero, CoreLight, 0);
            }
        }
        for (var ring = 0; ring < rings; ring++)
        for (var i = 0; i < sides; i++)
        {
            var at = first + ring * (sides + 1) + i;
            Face(at, at + sides + 1, at + sides + 2, at + 1);
        }

        float Uneven() => 0.9f + random.NextSingle() * 0.2f;
    }

    /// <summary>A twig on a flat face that shrinks to <paramref name="into"/> when its tree is far.</summary>
    /// <param name="across">From the middle to the right edge.</param>
    /// <param name="up">From the middle to the top edge.</param>
    public void Twig(Vector3 middle, Vector3 across, Vector3 up, Vector3 into, Crown crown, int picture)
    {
        var first = _near.Count;
        foreach (var corner in (ReadOnlySpan<Vector2>)[new(-1, -1), new(1, -1), new(1, 1), new(-1, 1)])
        {
            var at = middle + across * corner.X + up * corner.Y;
            Add(at, into, crown.NormalAt(at), crown.ColourAt(middle), new Vector2(corner.X + 1, 1 - corner.Y) / 2, 1, picture);
        }
        Face(first, first + 1, first + 2, first + 3);
    }

    public ArrayMesh Build()
    {
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _near.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _colours.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV] = _corners.ToArray();
        arrays[(int)Mesh.ArrayType.TexUV2] = _details.ToArray();
        arrays[(int)Mesh.ArrayType.Custom0] = _far.ToArray();
        arrays[(int)Mesh.ArrayType.Index] = _indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays, flags: (Mesh.ArrayFormat)((long)Mesh.ArrayCustomFormat.RgbFloat << (int)Mesh.ArrayFormat.FormatCustom0Shift));
        return mesh;
    }

    /// <param name="nearLight">How bright it is near, compared with far away.</param>
    private void Add(Vector3 near, Vector3 far, Vector3 normal, Color colour, Vector2 corner, float nearLight, int picture)
    {
        _near.Add(near);
        foreach (var value in (ReadOnlySpan<float>)[far.X, far.Y, far.Z]) _far.Add(value);
        _normals.Add(normal);
        _colours.Add(colour);
        _corners.Add(corner);
        _details.Add(new Vector2(nearLight, picture));
    }

    /// <summary>Corners run clockwise as seen from outside, which is the side Godot draws.</summary>
    private void Face(int a, int b, int c, int d)
    {
        foreach (var corner in (ReadOnlySpan<int>)[a, b, c, a, c, d]) _indices.Add(corner);
    }
}
