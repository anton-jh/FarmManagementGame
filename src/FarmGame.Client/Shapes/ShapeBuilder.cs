using Godot;

namespace FarmGame.Client.Shapes;

/// <summary>Builds meshes from simple coloured solids. All of the game's models are made with it.</summary>
public sealed class ShapeBuilder
{
    private static readonly Lazy<ShaderMaterial> Scenery = new(() => new ShaderMaterial { Shader = GD.Load<Shader>("res://Shapes/scenery.gdshader") });

    /// <summary>For what keeps its colours under an overlay. Shows the gloss of each paint.</summary>
    private static readonly Lazy<ShaderMaterial> Vivid = new(() => new ShaderMaterial { Shader = GD.Load<Shader>("res://Shapes/vivid.gdshader") });

    /// <summary>How finely positions are told apart where solids are smoothed.</summary>
    private const float PositionsPerMetre = 5000;

    private readonly List<Vector3> _vertices = [];
    private readonly List<Vector3> _normals = [];
    private readonly List<Color> _colours = [];
    private readonly List<Glow?> _glows = [];

    /// <summary>Applied to everything added after it is set.</summary>
    public Transform3D Transform { get; set; } = Transform3D.Identity;

    /// <summary>Edges of a solid that turn less than this are drawn smooth. 0 draws every face flat.</summary>
    public float SmoothDegrees { get; init; }

    /// <param name="outward">Any direction on the side the triangle is seen from.</param>
    public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 outward, Paint paint)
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
            _colours.Add(new Color(paint.Colour, paint.Gloss));
            _glows.Add(paint.Glow);
        }
    }

    /// <summary>A four-sided face; corners in order around it.</summary>
    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Paint paint)
    {
        Triangle(a, b, c, outward, paint);
        Triangle(a, c, d, outward, paint);
    }

    /// <summary>A box standing on <paramref name="baseCentre"/>.</summary>
    public void Box(Vector3 baseCentre, Vector3 size, Paint paint) => Frustum(baseCentre, size, new Vector2(size.X, size.Z), paint);

    /// <summary>A box whose top may be smaller than its base.</summary>
    public void Frustum(Vector3 baseCentre, Vector3 size, Vector2 topSize, Paint paint)
    {
        Span<Vector3> low = stackalloc Vector3[4], high = stackalloc Vector3[4];
        for (var i = 0; i < 4; i++)
        {
            float sx = i is 0 or 3 ? -0.5f : 0.5f, sz = i < 2 ? -0.5f : 0.5f;
            low[i] = baseCentre + new Vector3(sx * size.X, 0, sz * size.Z);
            high[i] = baseCentre + new Vector3(sx * topSize.X, size.Y, sz * topSize.Y);
        }
        Solid(low, high, paint);
    }

    /// <summary>A round solid along <paramref name="axis"/>, straight or tapering.</summary>
    public void Cylinder(Vector3 from, Vector3 axis, float fromRadius, float toRadius, int sides, Paint paint)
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
        Solid(low, high, paint);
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
    public void GableRoof(Vector3 baseCentre, float width, float depth, float rise, Paint paint)
    {
        var alongX = width >= depth;
        var ridge = alongX ? new Vector3(width / 2, 0, 0) : new Vector3(0, 0, depth / 2);
        var side = alongX ? new Vector3(0, 0, depth / 2) : new Vector3(width / 2, 0, 0);
        Vector3 top = baseCentre + Vector3.Up * rise, r0 = top - ridge, r1 = top + ridge;
        foreach (var s in (ReadOnlySpan<Vector3>)[side, -side])
            Quad(baseCentre - ridge + s, baseCentre + ridge + s, r1, r0, s + Vector3.Up, paint);
        Triangle(baseCentre - ridge + side, baseCentre - ridge - side, r0, -ridge, paint);
        Triangle(baseCentre + ridge + side, baseCentre + ridge - side, r1, ridge, paint);
    }

    /// <summary>A straight bar with a rectangular section.</summary>
    /// <param name="height">Measured upwards, or along Z for an upright bar.</param>
    public void Beam(Vector3 from, Vector3 to, float width, float height, Paint paint)
    {
        var along = (to - from).Normalized();
        var side = along.Cross(Math.Abs(along.Y) > 0.95f ? Vector3.Forward : Vector3.Up).Normalized();
        var up = side.Cross(along);
        Vector3 s = side * width / 2, u = up * height / 2;
        Solid([from - s - u, from + s - u, from + s + u, from - s + u], [to - s - u, to + s - u, to + s + u, to - s + u], paint);
    }

    /// <summary>Bars of the same thickness from point to point.</summary>
    public void Rail(float thickness, Paint paint, params ReadOnlySpan<Vector3> points)
    {
        for (var i = 1; i < points.Length; i++) Beam(points[i - 1], points[i], thickness, thickness, paint);
    }

    /// <summary>A flat or tapering sheet with a thickness; corners in order around it.</summary>
    public void Plate(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 thickness, Paint paint) =>
        Solid([a, b, c, d], [a + thickness, b + thickness, c + thickness, d + thickness], paint);

    /// <summary>A side outline drawn out sideways, with bevelled edges at both ends.</summary>
    /// <param name="outline">Corners in order around it, as (Z, Y). It may have hollows.</param>
    /// <param name="shape">Moves every corner, to taper the solid.</param>
    public void Extrude(IReadOnlyList<Vector2> outline, float fromX, float toX, Paint paint, float bevel = 0, Func<Vector3, Vector3>? shape = null)
    {
        var start = _vertices.Count;
        var turn = 0f;
        for (var i = 0; i < outline.Count; i++) turn += outline[i].Cross(outline[(i + 1) % outline.Count]);
        Vector2[] rim = turn < 0 ? [.. outline.Reverse()] : [.. outline];
        var face = new Vector2[rim.Length];
        for (var i = 0; i < rim.Length; i++)
        {
            Vector2 before = Outward((i + rim.Length - 1) % rim.Length), after = Outward(i);
            face[i] = rim[i] - bevel * (before + after) / Math.Max(0.4f, 1 + before.Dot(after));
        }
        for (var i = 0; i < rim.Length; i++)
        {
            var j = (i + 1) % rim.Length;
            var outward = new Vector3(0, Outward(i).Y, Outward(i).X);
            Quad(At(rim[i], fromX + bevel), At(rim[j], fromX + bevel), At(rim[j], toX - bevel), At(rim[i], toX - bevel), outward, paint);
            if (bevel <= 0) continue;
            Quad(At(rim[i], fromX + bevel), At(rim[j], fromX + bevel), At(face[j], fromX), At(face[i], fromX), outward + Vector3.Left, paint);
            Quad(At(rim[i], toX - bevel), At(rim[j], toX - bevel), At(face[j], toX), At(face[i], toX), outward + Vector3.Right, paint);
        }
        var triangles = Geometry2D.TriangulatePolygon(face);
        if (triangles.Length == 0) throw new ArgumentException("The outline crosses itself, or is too small for its bevel.", nameof(outline));
        for (var i = 0; i < triangles.Length; i += 3)
        {
            Vector2 a = face[triangles[i]], b = face[triangles[i + 1]], c = face[triangles[i + 2]];
            Triangle(At(a, fromX), At(b, fromX), At(c, fromX), Vector3.Left, paint);
            Triangle(At(a, toX), At(b, toX), At(c, toX), Vector3.Right, paint);
        }
        Smooth(start);

        Vector2 Outward(int edge)
        {
            var along = (rim[(edge + 1) % rim.Length] - rim[edge]).Normalized();
            return new Vector2(along.Y, -along.X);
        }

        Vector3 At(Vector2 corner, float x)
        {
            var at = new Vector3(x, corner.Y, corner.X);
            return shape?.Invoke(at) ?? at;
        }
    }

    /// <summary>A round surface about an axis along X.</summary>
    /// <param name="profile">(X, radius) from the centre. Going to a larger X, the outside is away from the axis.</param>
    public void Turned(Vector3 centre, ReadOnlySpan<Vector2> profile, int sides, Paint paint)
    {
        var start = _vertices.Count;
        for (var k = 0; k + 1 < profile.Length; k++)
        for (var i = 0; i < sides; i++)
        {
            var step = profile[k + 1] - profile[k];
            var middle = Around((i + 0.5f) / sides);
            Vector3 a = Around((float)i / sides), b = Around((float)((i + 1) % sides) / sides);
            Quad(centre + On(a, profile[k]), centre + On(b, profile[k]), centre + On(b, profile[k + 1]), centre + On(a, profile[k + 1]), Vector3.Left * step.Y + middle * step.X, paint);
        }
        Smooth(start);

        static Vector3 On(Vector3 around, Vector2 point) => Vector3.Right * point.X + around * point.Y;
        static Vector3 Around(float share)
        {
            var (sin, cos) = MathF.SinCos(MathF.Tau * share);
            return new Vector3(0, sin, cos);
        }
    }

    /// <summary>A convex solid between two rings with the same number of corners.</summary>
    private void Solid(ReadOnlySpan<Vector3> low, ReadOnlySpan<Vector3> high, Paint paint)
    {
        var start = _vertices.Count;
        Vector3 lowCentre = Vector3.Zero, highCentre = Vector3.Zero;
        foreach (var p in low) lowCentre += p / low.Length;
        foreach (var p in high) highCentre += p / high.Length;
        var centre = (lowCentre + highCentre) / 2;
        for (var i = 0; i < low.Length; i++)
        {
            var j = (i + 1) % low.Length;
            Quad(low[i], low[j], high[j], high[i], (low[i] + low[j] + high[i] + high[j]) / 4 - centre, paint);
            Triangle(lowCentre, low[i], low[j], lowCentre - highCentre, paint);
            Triangle(highCentre, high[i], high[j], highCentre - lowCentre, paint);
        }
        Smooth(start);
    }

    /// <summary>Smooths the edges of the solid added since <paramref name="start"/>. Large faces count for more, so they stay flat and bevels look round.</summary>
    private void Smooth(int start)
    {
        if (SmoothDegrees <= 0) return;
        var limit = MathF.Cos(Mathf.DegToRad(SmoothDegrees));
        var corners = new Dictionary<Vector3I, List<int>>();
        for (var i = start; i < _vertices.Count; i++)
        {
            var key = (Vector3I)(_vertices[i] * PositionsPerMetre).Round();
            if (!corners.TryGetValue(key, out var same)) corners[key] = same = [];
            same.Add(i);
        }
        var smooth = new Vector3[_vertices.Count - start];
        foreach (var same in corners.Values)
        foreach (var i in same)
        {
            var sum = Vector3.Zero;
            foreach (var j in same)
                if (_normals[i].Dot(_normals[j]) > limit) sum += _normals[j] * AreaOfTriangleAt(j);
            smooth[i - start] = sum.Normalized();
        }
        for (var i = 0; i < smooth.Length; i++) _normals[start + i] = smooth[i];

        float AreaOfTriangleAt(int vertex)
        {
            var first = vertex - vertex % 3;
            return (_vertices[first + 1] - _vertices[first]).Cross(_vertices[first + 2] - _vertices[first]).Length() / 2;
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
        // Without these, the shader reads zeros, which don't glow.
        if (_glows.Exists(g => g is not null))
        {
            arrays[(int)Mesh.ArrayType.TexUV] = _glows.Select(g => g is { } glow ? new Vector2((int)glow.Kind, glow.Colour.R) : Vector2.Zero).ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = _glows.Select(g => g is { } glow ? new Vector2(glow.Colour.G, glow.Colour.B) : Vector2.Zero).ToArray();
        }
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, (muted ? Scenery : Vivid).Value);
        return mesh;
    }

    public MeshInstance3D ToNode(bool castShadow = true) => new()
    {
        Mesh = ToMesh(),
        CastShadow = castShadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
    };
}
