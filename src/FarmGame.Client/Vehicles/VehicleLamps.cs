using FarmGame.Client.Style;
using FarmGame.Core.Simulation;
using Godot;

namespace FarmGame.Client.Vehicles;

/// <summary>The lamps of one vehicle and of what is attached to it. They are on while it drives or works, and its beacons while it drives on a road.</summary>
public sealed class VehicleLamps
{
    private const float BeamEnergy = 7;

    /// <summary>Between these speeds the beam fades out. Above them vehicles cross a field several times a second, and it would flicker.</summary>
    private const double BeamSteadySpeed = 60, BeamFlickerSpeed = 600;

    /// <summary>Between these speeds the lamps fade out. Above them vehicles start and stop many times a second.</summary>
    private const double LampsSteadySpeed = 3600, LampsFlickerSpeed = 21_600;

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

    /// <summary>How brightly the lamps shine now, from 0 when they are off to 1.</summary>
    public float Strength { get; private set; }

    /// <param name="lampLight">How strongly lamps show at this time of day.</param>
    /// <param name="speed">Simulated seconds per real second while the game runs.</param>
    public void Update(MeshInstance3D node, long nowMs, float lampLight, int speed)
    {
        var isOnRoad = _vehicle.SurfaceAt(nowMs) == Core.Routing.RouteSurface.Road;
        var areOn = isOnRoad || _vehicle.Activity is not (Standing or InLine);
        var steadiness = SteadinessAt(speed, LampsSteadySpeed, LampsFlickerSpeed);
        Strength = areOn ? steadiness : 0;
        Set(node, Strength);
        node.SetInstanceShaderParameter(BeaconsParameter, isOnRoad ? steadiness : 0);

        _beam.LightEnergy = areOn ? BeamEnergy * lampLight * SteadinessAt(speed, BeamSteadySpeed, BeamFlickerSpeed) : 0;
        _beam.Visible = _beam.LightEnergy > 0;
    }

    /// <summary>Sets how brightly the lamps of a model shine, from 0 to 1.</summary>
    public static void Set(MeshInstance3D node, float strength) => node.SetInstanceShaderParameter(LampsParameter, strength);

    /// <summary>1 up to the steady speed, falling to 0 at the speed where it would flicker.</summary>
    private static float SteadinessAt(int speed, double steadySpeed, double flickerSpeed) =>
        1 - (float)Math.Clamp(Math.Log(speed / steadySpeed) / Math.Log(flickerSpeed / steadySpeed), 0, 1);
}
