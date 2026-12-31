using FarmGame.Client.Style;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Vehicles;

/// <summary>The lamps of one vehicle and of what is attached to it. They are on while it drives or works, and its beacons while it drives on a road.</summary>
public sealed class VehicleLamps
{
    private const float BeamEnergy = 7;

    /// <summary>Up to this speed the beam shows fully.</summary>
    private const double SteadySpeed = 60;

    /// <summary>From this speed vehicles cross a field several times a second, and their beams would flicker.</summary>
    private const double FlickerSpeed = 600;

    private static readonly StringName LampsParameter = "lamps";
    private static readonly StringName BeaconsParameter = "beacons";

    private readonly Vehicle _vehicle;
    private readonly SpotLight3D _beam;

    /// <param name="node">The vehicle's model. The beam goes along with it.</param>
    public VehicleLamps(Vehicle vehicle, MeshInstance3D node)
    {
        _vehicle = vehicle;
        _beam = new SpotLight3D
        {
            Position = VehicleModels.HeadlightsOf(vehicle.Type),
            RotationDegrees = new Vector3(-13, 0, 0),
            SpotRange = 48,
            SpotAngle = 32,
            SpotAngleAttenuation = 0.8f,
            SpotAttenuation = 0.7f,
            LightColor = Palette.LampLight,
            LightSpecular = 0.2f,
            Visible = false,
        };
        node.AddChild(_beam);
    }

    public bool AreOn { get; private set; }

    /// <param name="lampLight">How strongly lamps show at this time of day.</param>
    /// <param name="speed">Simulated seconds per real second while the game runs.</param>
    public void Update(MeshInstance3D node, long nowMs, float lampLight, int speed)
    {
        var isOnRoad = _vehicle.SurfaceAt(nowMs) == Core.Routing.RouteSurface.Road;
        AreOn = isOnRoad || _vehicle.Activity is not (Standing or InLine);
        Set(node, AreOn);
        node.SetInstanceShaderParameter(BeaconsParameter, isOnRoad ? 1f : 0f);

        var steadiness = 1 - Math.Clamp(Math.Log(speed / SteadySpeed) / Math.Log(FlickerSpeed / SteadySpeed), 0, 1);
        _beam.LightEnergy = AreOn ? BeamEnergy * lampLight * (float)steadiness : 0;
        _beam.Visible = _beam.LightEnergy > 0;
    }

    /// <summary>Turns the lamps of a model on or off.</summary>
    public static void Set(MeshInstance3D node, bool areOn) => node.SetInstanceShaderParameter(LampsParameter, areOn ? 1f : 0f);
}
