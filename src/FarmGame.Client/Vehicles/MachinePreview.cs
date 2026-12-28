using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Vehicles;

/// <summary>A picture of a vehicle with what is attached to it, or of an implement. Drawn once for each <see cref="Show(Vehicle)"/> that changes something.</summary>
public sealed partial class MachinePreview : TextureRect
{
    /// <summary>Drawn larger than shown, for clean edges.</summary>
    private const int Oversize = 2;
    private const float MarginShare = 1.08f;
    private const float CameraDistanceMetres = 60;

    /// <summary>From in front of the machine, above and to one side.</summary>
    private static readonly Basis View = Basis.FromEuler(new Vector3(Mathf.DegToRad(-24), Mathf.DegToRad(212), 0));

    private readonly MachineModels _models;
    private readonly SubViewport _picture;
    private readonly Camera3D _camera = new() { Projection = Camera3D.ProjectionType.Orthogonal, Far = 2 * CameraDistanceMetres };
    private readonly Node3D _parts = new();
    private MountedImplements? _shown;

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
        _picture.AddChild(_parts);
        AddChild(_picture);
    }

    public override void _Ready() => Texture = _picture.GetTexture();

    public void Show(Vehicle vehicle)
    {
        // What is attached is replaced as a whole when it changes.
        if (ReferenceEquals(vehicle.Mounted, _shown)) return;
        _shown = vehicle.Mounted;
        Picture([(_models.Of(vehicle), 0), .. vehicle.Mounted.Items.Select(i => (_models.Of(i.Implement.Id), MachineModels.BehindMetres(vehicle.Mounted, i.Implement.Id)))], _models.ShapeOf(vehicle));
    }

    public void Show(Implement implement)
    {
        var model = _models.Of(implement.Id);
        Picture([(model, 0)], model.GetAabb());
    }

    private void Picture(IEnumerable<(ArrayMesh Mesh, float BehindMetres)> parts, Aabb shape)
    {
        foreach (var old in _parts.GetChildren()) old.Free();
        foreach (var (mesh, behind) in parts) _parts.AddChild(new MeshInstance3D { Mesh = mesh, Position = Vector3.Back * behind });

        // Just large enough for the shape's corners as the camera sees them.
        var toView = View.Inverse();
        var seen = new Aabb(toView * shape.GetEndpoint(0), Vector3.Zero);
        for (var i = 1; i < 8; i++) seen = seen.Expand(toView * shape.GetEndpoint(i));
        var aspect = (float)_picture.Size.X / _picture.Size.Y;
        _camera.Size = Math.Max(seen.Size.Y, seen.Size.X / aspect) * MarginShare;
        _camera.Transform = new Transform3D(View, View * (seen.GetCenter() + Vector3.Back * CameraDistanceMetres));
        _picture.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
    }
}
