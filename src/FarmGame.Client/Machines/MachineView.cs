using FarmGame.Client.Terrain;
using FarmGame.Core.FieldWork;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Machines;

/// <summary>Draws every machine where the simulation says it is now. Machines grow as the camera moves away so they stay readable.</summary>
public sealed partial class MachineView : Node3D
{
    private const float MaxScale = 10;

    /// <summary>A machine is kept at least this share of the view's height long, up to <see cref="MaxScale"/>.</summary>
    private const float MinShareOfView = 0.08f;

    private const float MinClickPx = 12;

    private readonly FarmSimulation _simulation;
    private readonly MapSurface _surface;
    private readonly MeshInstance3D[] _machines;

    public MachineView(FarmSimulation simulation, MapSurface surface)
    {
        _simulation = simulation;
        _surface = surface;
        var models = simulation.Machines.Select(m => m.Implement).Distinct().ToDictionary(i => i, MachineModels.Create);
        _machines = simulation.Machines.Select(m => new MeshInstance3D { Mesh = models[m.Implement] }).ToArray();
        foreach (var machine in _machines) AddChild(machine);
    }

    /// <summary>Places every machine for the simulation's current time.</summary>
    /// <param name="viewHeightMetres">How much ground the view shows from top to bottom, seen straight on.</param>
    public void Show(float viewHeightMetres)
    {
        var scale = Mathf.Clamp(viewHeightMetres * MinShareOfView / MachineModels.LengthMetres, 1, MaxScale);
        for (var i = 0; i < _machines.Length; i++) _machines[i].Transform = Place(_simulation.Machines[i].PoseAt(_simulation.NowMs), scale);
    }

    /// <summary>The machine under a screen position, if any; the nearest when several are.</summary>
    public Machine? At(Camera3D camera, Vector2 screen)
    {
        Machine? nearest = null;
        var nearestPx = float.PositiveInfinity;
        for (var i = 0; i < _machines.Length; i++)
        {
            var at = _machines[i].Position;
            var centre = camera.UnprojectPosition(at);
            var distance = centre.DistanceTo(screen);
            if (distance > Math.Max(ReachPx(camera, i), MinClickPx) || distance >= nearestPx) continue;
            nearestPx = distance;
            nearest = _simulation.Machines[i];
        }
        return nearest;
    }

    /// <summary>Half the machine's length across the view, in screen pixels as it is drawn now.</summary>
    public float ReachPx(Camera3D camera, int machine)
    {
        var at = _machines[machine].Position;
        return camera.UnprojectPosition(at).DistanceTo(camera.UnprojectPosition(at + camera.Basis.X * _machines[machine].Scale.X * MachineModels.LengthMetres / 2));
    }

    public Vector3 PositionOf(int machine)
    {
        var pose = _simulation.Machines[machine].PoseAt(_simulation.NowMs);
        return _surface.At(pose.XPx, pose.YPx);
    }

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
