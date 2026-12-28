using FarmGame.Client.Style;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Vehicles;

/// <summary>A picture of a vehicle with what is attached to it, or of an implement. Drawn again only when something in it changes.</summary>
public sealed partial class MachinePreview : TextureRect
{
    /// <summary>Drawn larger than shown, for clean edges.</summary>
    private const int Oversize = 2;
    private const float MarginShare = 1.08f;
    private const float CameraDistanceMetres = 60;

    /// <summary>From in front of the machine, above and to one side.</summary>
    private static readonly Basis View = Basis.FromEuler(new Vector3(Mathf.DegToRad(-24), Mathf.DegToRad(212), 0));

    private static readonly StandardMaterial3D MarkMaterial = new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        AlbedoColor = new Color(Palette.HoverOutline, 0.45f),
    };

    /// <param name="Implement">Null for the vehicle.</param>
    private sealed record Part(MeshInstance3D Node, TriangleMesh Shape, ImplementId? Implement);

    private readonly MachineModels _models;
    private readonly SubViewport _picture;
    private readonly Camera3D _camera = new() { Projection = Camera3D.ProjectionType.Orthogonal, Far = 2 * CameraDistanceMetres };
    private readonly List<Part> _parts = [];
    private (Vehicle Vehicle, MountedImplements Mounted)? _shown;

    public MachinePreview(MachineModels models, Vector2I sizePx)
    {
        _models = models;
        CustomMinimumSize = sizePx;
        ExpandMode = ExpandModeEnum.IgnoreSize;
        StretchMode = StretchModeEnum.KeepAspectCentered;
        MouseFilter = MouseFilterEnum.Ignore;
        _picture = new SubViewport
        {
            Size = sizePx * Oversize,
            OwnWorld3D = true,
            TransparentBg = true,
            Msaa3D = Viewport.Msaa.Msaa4X,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled,
        };
        _camera.Environment = new Godot.Environment
        {
            AmbientLightSource = Godot.Environment.AmbientSource.Color,
            AmbientLightColor = Colors.White,
            AmbientLightEnergy = 0.5f,
        };
        _picture.AddChild(_camera);
        _picture.AddChild(new DirectionalLight3D { Basis = Basis.FromEuler(new Vector3(Mathf.DegToRad(-50), Mathf.DegToRad(170), 0)) });
        AddChild(_picture);
    }

    public override void _Ready() => Texture = _picture.GetTexture();

    public void Show(Vehicle vehicle) => Show(vehicle, vehicle.Mounted);

    /// <summary>The vehicle as it is with other implements attached.</summary>
    public void Show(Vehicle vehicle, MountedImplements mounted)
    {
        // What is attached is replaced as a whole when it changes.
        if (_shown is { } shown && shown.Vehicle == vehicle && shown.Mounted.Equals(mounted)) return;
        _shown = (vehicle, mounted);
        Picture([(_models.Of(vehicle.Type), 0, null), .. mounted.Items.Select(i => (_models.Of(i.Implement.Type), MachineModels.BehindMetres(mounted, i.Implement.Id), (ImplementId?)i.Implement.Id))], _models.ShapeOf(vehicle, mounted));
    }

    public void Show(Implement implement)
    {
        var model = _models.Of(implement.Type);
        Picture([(model, 0, implement.Id)], model.GetAabb());
    }

    public void Show(VehicleType type) => ShowAlone(_models.Of(type));

    public void Show(ImplementType type) => ShowAlone(_models.Of(type));

    private void ShowAlone(ArrayMesh model) => Picture([(model, 0, null)], model.GetAabb());

    /// <summary>Marks these implements and no others.</summary>
    public void Mark(IReadOnlyCollection<ImplementId> implements)
    {
        foreach (var part in _parts) part.Node.MaterialOverlay = part.Implement is { } id && implements.Contains(id) ? MarkMaterial : null;
        Redraw();
    }

    /// <summary>Whether a machine is seen at a position in this control.</summary>
    /// <param name="implement">The implement seen there, or null for the vehicle or nothing. What is in front hides what is behind it.</param>
    public bool IsOnMachine(Vector2 position, out ImplementId? implement)
    {
        var seen = (position - Size / 2) / ShownScale + (Vector2)_picture.Size / 2;
        Vector3 from = _camera.ProjectRayOrigin(seen), along = _camera.ProjectRayNormal(seen);
        // Between thin parts such as tines, the box around the whole machine counts.
        var part = Nearest(p => ShapeEntry(p, from, along)) ?? Nearest(p => Entry(p.Node.Transform * p.Node.GetAabb(), from, along));
        implement = part?.Implement;
        return part is not null;
    }

    private Part? Nearest(Func<Part, float?> metresTo) => _parts.Where(p => metresTo(p) is not null).MinBy(metresTo);

    /// <summary>How far along a line it meets a machine's surface, or null if it misses it.</summary>
    private static float? ShapeEntry(Part part, Vector3 from, Vector3 along)
    {
        var hit = part.Shape.IntersectRay(from - part.Node.Position, along);
        return hit.Count > 0 ? (hit["position"].AsVector3() + part.Node.Position - from).Dot(along) : null;
    }

    /// <summary>Where the top of an implement is in this control.</summary>
    public Vector2 TopOf(ImplementId implement)
    {
        var node = _parts.Find(p => p.Implement == implement)!.Node;
        var box = node.Transform * node.GetAabb();
        return (_camera.UnprojectPosition(box.GetCenter() + Vector3.Up * box.Size.Y / 2) - (Vector2)_picture.Size / 2) * ShownScale + Size / 2;
    }

    /// <summary>The picture is drawn as large as fits, in the middle.</summary>
    private float ShownScale => Math.Min(Size.X / _picture.Size.X, Size.Y / _picture.Size.Y);

    /// <summary>How far along a line it enters a box, or null if it misses it.</summary>
    private static float? Entry(Aabb box, Vector3 from, Vector3 along)
    {
        float enter = float.NegativeInfinity, leave = float.PositiveInfinity;
        for (var axis = 0; axis < 3; axis++)
        {
            float a = (box.Position[axis] - from[axis]) / along[axis], b = (box.End[axis] - from[axis]) / along[axis];
            (enter, leave) = (Math.Max(enter, Math.Min(a, b)), Math.Min(leave, Math.Max(a, b)));
        }
        return enter <= leave ? enter : null;
    }

    private void Redraw() => _picture.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;

    private void Picture(IEnumerable<(ArrayMesh Mesh, float BehindMetres, ImplementId? Implement)> parts, Aabb shape)
    {
        foreach (var old in _parts) old.Node.Free();
        _parts.Clear();
        foreach (var (mesh, behind, implement) in parts)
        {
            var node = new MeshInstance3D { Mesh = mesh, Position = Vector3.Back * behind };
            _parts.Add(new Part(node, mesh.GenerateTriangleMesh(), implement));
            _picture.AddChild(node);
        }

        // Just large enough for the shape's corners as the camera sees them.
        var toView = View.Inverse();
        var seen = new Aabb(toView * shape.GetEndpoint(0), Vector3.Zero);
        for (var i = 1; i < 8; i++) seen = seen.Expand(toView * shape.GetEndpoint(i));
        var aspect = (float)_picture.Size.X / _picture.Size.Y;
        _camera.Size = Math.Max(seen.Size.Y, seen.Size.X / aspect) * MarginShare;
        _camera.Transform = new Transform3D(View, View * (seen.GetCenter() + Vector3.Back * CameraDistanceMetres));
        Redraw();
    }
}
