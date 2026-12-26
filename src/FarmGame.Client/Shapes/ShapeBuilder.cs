using Godot;

namespace FarmGame.Client.Shapes;

/// <summary>Builds flat-shaded meshes from simple coloured solids. All of the game's models are made with it.</summary>
public sealed class ShapeBuilder
{
    private static readonly Lazy<ShaderMaterial> Scenery = new(() => new ShaderMaterial { Shader = GD.Load<Shader>("res://Shapes/scenery.gdshader") });

    private static readonly StandardMaterial3D Vivid = new()
    {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        Roughness = 1,
        MetallicSpecular = 0.2f,
    };

    private readonly List<Vector3> _vertices = [];
    private readonly List<Vector3> _normals = [];
    private readonly List<Color> _colours = [];

    /// <summary>Applied to everything added after it is set.</summary>
    public Transform3D Transform { get; set; } = Transform3D.Identity;

    /// <param name="outward">Any direction on the side the triangle is seen from.</param>
    public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Color colour)
    {
        (a, b, c, outward) = (Transform * a, Transform * b, Transform * c, Transform.Basis * outward);
        var normal = (b - a).Cross(c - a);
        if (normal.LengthSquared() < 1e-12f) return;
        // Godot draws the side from which the corners run clockwise.
        if (normal.Dot(outward) > 0) (b, c) = (c, b);
        else normal = -normal;
        normal = normal.Normalized();
        foreach (var corner in (ReadOnlySpan<Vector3>)[a, b, c])
        {
            _vertices.Add(corner);
            _normals.Add(normal);
            _colours.Add(colour);
        }
    }

    /// <summary>A four-sided face; corners in order around it.</summary>
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Color colour)
    {
        Triangle(a, b, c, outward, colour);
        Triangle(a, c, d, outward, colour);
    }

    /// <summary>A box standing on <paramref name="baseCentre"/>.</summary>
    public void Box(Vector3 baseCentre, Vector3 size, Color colour) => Frustum(baseCentre, size, new Vector2(size.X, size.Z), colour);

    /// <summary>A box whose top may be smaller than its base.</summary>
    public void Frustum(Vector3 baseCentre, Vector3 size, Vector2 topSize, Color colour)
    {
        Span<Vector3> low = stackalloc Vector3[4], high = stackalloc Vector3[4];
        for (var i = 0; i < 4; i++)
        {
            float sx = i is 0 or 3 ? -0.5f : 0.5f, sz = i < 2 ? -0.5f : 0.5f;
            low[i] = baseCentre + new Vector3(sx * size.X, 0, sz * size.Z);
            high[i] = baseCentre + new Vector3(sx * topSize.X, size.Y, sz * topSize.Y);
        }
        Solid(low, high, colour);
    }

    /// <summary>A round solid along <paramref name="axis"/>, straight or tapering.</summary>
    public void Cylinder(Vector3 from, Vector3 axis, float fromRadius, float toRadius, int sides, Color colour)
    {
        var along = axis.Normalized();
        var u = along.Cross(Math.Abs(along.Y) > 0.9f ? Vector3.Right : Vector3.Up).Normalized();
        var v = along.Cross(u);
        Span<Vector3> low = stackalloc Vector3[sides], high = stackalloc Vector3[sides];
        for (var i = 0; i < sides; i++)
        {
            var (sin, cos) = MathF.SinCos(MathF.Tau * i / sides);
            var outward = u * cos + v * sin;
            low[i] = from + outward * fromRadius;
            high[i] = from + axis + outward * toRadius;
        }
        Solid(low, high, colour);
    }

    /// <summary>An uneven round shape, such as a tree's crown, lighter towards its top.</summary>
    public void Blob(Vector3 centre, Vector3 radius, int sides, int rings, Color low, Color high, Random random)
    {
        var points = new Vector3[rings + 1, sides];
        for (var ring = 0; ring <= rings; ring++)
        {
            var (sin, cos) = MathF.SinCos(MathF.PI * ring / rings);
            for (var i = 0; i < sides; i++)
            {
                var angle = MathF.Tau * (i + ring * 0.5f) / sides;
                var uneven = ring == 0 || ring == rings ? 1 : 0.86f + random.NextSingle() * 0.28f;
                points[ring, i] = centre + new Vector3(sin * MathF.Cos(angle), -cos, sin * MathF.Sin(angle)) * radius * uneven;
            }
        }
        Color Shade(Vector3 a, Vector3 b, Vector3 c) => low.Lerp(high, Mathf.Clamp(((a.Y + b.Y + c.Y) / 3 - centre.Y) / radius.Y * 0.5f + 0.5f, 0, 1));
        for (var ring = 0; ring < rings; ring++)
        for (var i = 0; i < sides; i++)
        {
            var next = (i + 1) % sides;
            Vector3 a = points[ring, i], b = points[ring, next], c = points[ring + 1, i], d = points[ring + 1, next];
            if (ring > 0) Triangle(a, b, c, (a + b + c) / 3 - centre, Shade(a, b, c));
            if (ring < rings - 1) Triangle(b, d, c, (b + d + c) / 3 - centre, Shade(b, d, c));
        }
    }

    /// <summary>A pitched roof over a rectangle, with its ridge along the longer side.</summary>
    public void GableRoof(Vector3 baseCentre, float width, float depth, float rise, Color colour)
    {
        var alongX = width >= depth;
        var ridge = alongX ? new Vector3(width / 2, 0, 0) : new Vector3(0, 0, depth / 2);
        var side = alongX ? new Vector3(0, 0, depth / 2) : new Vector3(width / 2, 0, 0);
        Vector3 top = baseCentre + Vector3.Up * rise, r0 = top - ridge, r1 = top + ridge;
        foreach (var s in (ReadOnlySpan<Vector3>)[side, -side])
            Quad(baseCentre - ridge + s, baseCentre + ridge + s, r1, r0, s + Vector3.Up, colour);
        Triangle(baseCentre - ridge + side, baseCentre - ridge - side, r0, -ridge, colour);
        Triangle(baseCentre + ridge + side, baseCentre + ridge - side, r1, ridge, colour);
    }

    /// <summary>A convex solid between two rings with the same number of corners.</summary>
    private void Solid(ReadOnlySpan<Vector3> low, ReadOnlySpan<Vector3> high, Color colour)
    {
        Vector3 lowCentre = Vector3.Zero, highCentre = Vector3.Zero;
        foreach (var p in low) lowCentre += p / low.Length;
        foreach (var p in high) highCentre += p / high.Length;
        var centre = (lowCentre + highCentre) / 2;
        for (var i = 0; i < low.Length; i++)
        {
            var j = (i + 1) % low.Length;
            Quad(low[i], low[j], high[j], high[i], (low[i] + low[j] + high[i] + high[j]) / 4 - centre, colour);
            Triangle(lowCentre, low[i], low[j], lowCentre - highCentre, colour);
            Triangle(highCentre, high[i], high[j], highCentre - lowCentre, colour);
        }
    }

    /// <param name="muted">Turn grey under an overlay, like the ground around it.</param>
    public ArrayMesh ToMesh(bool muted = true)
    {
        var mesh = new ArrayMesh();
        if (_vertices.Count == 0) return mesh;
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = _vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal] = _normals.ToArray();
        arrays[(int)Mesh.ArrayType.Color] = _colours.ToArray();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, muted ? Scenery.Value : Vivid);
        return mesh;
    }

    public MeshInstance3D ToNode(bool castShadow = true) => new()
    {
        Mesh = ToMesh(),
        CastShadow = castShadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
    };
}
