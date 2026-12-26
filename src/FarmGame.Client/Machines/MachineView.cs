using FarmGame.Client.Terrain;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Machines;

/// <summary>Draws a machine for each worked field, where its pass says it is now. Machines grow as the camera moves away so they stay readable.</summary>
public sealed partial class MachineView : Node3D
{
    private const float MaxScale = 10;

    /// <summary>A machine is kept at least this share of the view's height long, up to <see cref="MaxScale"/>.</summary>
    private const float MinShareOfView = 0.08f;

    private readonly FarmSimulation _simulation;
    private readonly MapSurface _surface;
    private readonly MeshInstance3D[] _machines;
    private readonly Dictionary<ImplementId, ArrayMesh> _models = [];

    public MachineView(FarmSimulation simulation, MapSurface surface)
    {
        _simulation = simulation;
        _surface = surface;
        _machines = simulation.WorkedFields.Select(_ => new MeshInstance3D()).ToArray();
        foreach (var machine in _machines) AddChild(machine);
    }

    /// <summary>Places every machine for the simulation's current time.</summary>
    /// <param name="viewHeightMetres">How much ground the view shows from top to bottom, seen straight on.</param>
    public void Show(float viewHeightMetres)
    {
        var scale = Mathf.Clamp(viewHeightMetres * MinShareOfView / MachineModels.LengthMetres, 1, MaxScale);
        for (var i = 0; i < _machines.Length; i++)
        {
            var field = _simulation.WorkedFields[i];
            var machine = _machines[i];
            machine.Visible = field.Implement is not null;
            if (field.Implement is not { } implement || field.PoseAt(_simulation.NowMs) is not { } pose) continue;

            if (!_models.TryGetValue(implement.Id, out var model)) _models[implement.Id] = model = MachineModels.Create(implement);
            if (machine.Mesh != model) machine.Mesh = model;
            machine.Transform = Place(pose, scale);
        }
    }

    public Vector3? PositionOf(int machine) =>
        _simulation.WorkedFields[machine].PoseAt(_simulation.NowMs) is { } pose ? _surface.At(pose.XPx, pose.YPx) : null;

    /// <summary>Stands on the ground, tilted to its slope.</summary>
    private Transform3D Place(MachinePose pose, float scale)
    {
        var at = _surface.At(pose.XPx, pose.YPx);
        var forward = new Vector3((float)pose.DirectionX, 0, (float)pose.DirectionY);
        var right = forward.Cross(Vector3.Up);
        var reach = MachineModels.LengthMetres * scale / 2;
        var along = forward * 2 * reach + Vector3.Up * (Height(at + forward * reach) - Height(at - forward * reach));
        var across = right * 2 * reach + Vector3.Up * (Height(at + right * reach) - Height(at - right * reach));
        var up = across.Cross(along).Normalized();
        return new Transform3D(Basis.LookingAt(along, up).Scaled(Vector3.One * scale), at);
    }

    private float Height(Vector3 at) => _surface.HeightAt(at.X, at.Z);
}
