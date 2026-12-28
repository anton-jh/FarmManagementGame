using FarmGame.Client.Terrain;
using Godot;

namespace FarmGame.Client.Marks;

/// <summary>Lines lying on the ground that are equally wide on screen at any zoom, with a dark edge so they show on any ground. Lines that belong to an overlay have no edge and show only where the overlay does.</summary>
public sealed partial class ScreenLine : MeshInstance3D
{
    private const float EdgePx = 1.5f;
    private const float LiftMetres = 5;
    private const float StepMetres = 6;

    private static readonly Color EdgeColour = new("17191b");
    private static readonly StringName DashMetres = "dash_metres";

    private readonly MapSurface _surface;
    private readonly ImmediateMesh _mesh = new();
    private readonly ShaderMaterial _line;

    public ScreenLine(MapSurface surface, Color colour, float widthPx, bool onOverlay = false)
    {
        _surface = surface;
        var shader = GD.Load<Shader>("res://Marks/line.gdshader");
        _line = Material(shader, colour, widthPx, priority: onOverlay ? 0 : 2);
        _line.SetShaderParameter("on_overlay", onOverlay);
        Mesh = _mesh;
        MaterialOverride = onOverlay ? _line : Material(shader, EdgeColour, widthPx + 2 * EdgePx, priority: 1);
        if (!onOverlay) MaterialOverride.NextPass = _line;
        CastShadow = ShadowCastingSetting.Off;
    }

    /// <summary>The length of a dash and its gap together; 0 for a solid line.</summary>
    public float Dash
    {
        set => _line.SetShaderParameter(DashMetres, value);
    }

    public Color Colour
    {
        set => _line.SetShaderParameter("colour", value);
    }

    public void Clear() => _mesh.ClearSurfaces();

    /// <summary>Adds a line through map positions in pixels.</summary>
    public void Add(IReadOnlyList<Vector2> pointsPx, bool closed)
    {
        var pieces = closed ? pointsPx.Count : pointsPx.Count - 1;
        var begun = false;
        var along = 0f;
        for (var i = 0; i < pieces; i++)
        {
            Vector2 a = pointsPx[i], b = pointsPx[(i + 1) % pointsPx.Count];
            var length = a.DistanceTo(b) * _surface.MetresPerPixel;
            if (length < 0.01f) continue;
            if (!begun) _mesh.SurfaceBegin(Godot.Mesh.PrimitiveType.Triangles);
            begun = true;

            var steps = Math.Max(1, (int)MathF.Ceiling(length / StepMetres));
            var from = At(a);
            for (var s = 1; s <= steps; s++)
            {
                var to = At(a.Lerp(b, (float)s / steps));
                AddPiece(from, to, along, along + length / steps);
                along += length / steps;
                from = to;
            }
        }
        if (begun) _mesh.SurfaceEnd();
    }

    private Vector3 At(Vector2 px) => _surface.At(px.X, px.Y);

    private void AddPiece(Vector3 from, Vector3 to, float alongFrom, float alongTo)
    {
        var direction = (to - from).Normalized();
        void Corner(Vector3 at, float side, float end, float along)
        {
            _mesh.SurfaceSetNormal(direction);
            _mesh.SurfaceSetUV(new Vector2(side, end));
            _mesh.SurfaceSetUV2(new Vector2(along, 0));
            _mesh.SurfaceAddVertex(at);
        }
        Corner(from, -1, -1, alongFrom);
        Corner(from, 1, -1, alongFrom);
        Corner(to, 1, 1, alongTo);
        Corner(from, -1, -1, alongFrom);
        Corner(to, 1, 1, alongTo);
        Corner(to, -1, 1, alongTo);
    }

    private static ShaderMaterial Material(Shader shader, Color colour, float widthPx, int priority)
    {
        var material = new ShaderMaterial { Shader = shader, RenderPriority = priority };
        material.SetShaderParameter("colour", colour);
        material.SetShaderParameter("width_px", widthPx);
        material.SetShaderParameter("lift_metres", LiftMetres);
        material.SetShaderParameter(DashMetres, 0f);
        return material;
    }
}
