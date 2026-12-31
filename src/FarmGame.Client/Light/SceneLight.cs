using FarmGame.Client.Style;
using Godot;

namespace FarmGame.Client.Light;

/// <summary>Lights the map by the time of day. The faster the days go by, the less they show.</summary>
public sealed partial class SceneLight : Node3D
{
    private const double SecondsPerDay = 86_400;

    /// <summary>Days this long on screen show fully.</summary>
    private const double FullDaySeconds = 120;

    /// <summary>Days this short on screen don't show at all.</summary>
    private const double HiddenDaySeconds = 8;

    /// <summary>How long it takes to fade between the time of day and plain daylight.</summary>
    private const float FadeSeconds = 1;

    private static readonly StringName TintParameter = "light_tint";
    private static readonly StringName LampLightParameter = "lamp_light";

    private readonly DirectionalLight3D _light = new()
    {
        ShadowEnabled = true,
        ShadowOpacity = 0.75f,
        DirectionalShadowMode = DirectionalLight3D.ShadowMode.Orthogonal,
    };

    private readonly Godot.Environment _environment = new()
    {
        BackgroundMode = Godot.Environment.BGMode.Color,
        AmbientLightSource = Godot.Environment.AmbientSource.Color,
    };

    /// <summary>How much of the time of day shows, from 0 to 1. Null before the first frame.</summary>
    private float? _strength;

    public SceneLight()
    {
        AddChild(_light);
        AddChild(new WorldEnvironment { Environment = _environment });
    }

    /// <summary>How strongly lamps show now, from 0 to 1.</summary>
    public float LampLight { get; private set; }

    /// <param name="speed">Simulated seconds per real second while the game runs.</param>
    /// <param name="isNeutral">Shows plain daylight, whatever the time.</param>
    public void Show(DateTime time, int speed, bool isNeutral, float shadowMetres, double delta)
    {
        var wanted = isNeutral ? 0 : StrengthAt(speed);
        _strength = Mathf.MoveToward(_strength ?? wanted, wanted, (float)delta / FadeSeconds);
        var state = LightState.Neutral.Lerp(Daylight.At(time), _strength.Value);

        _light.RotationDegrees = new Vector3(-state.HeightDegrees, state.YawDegrees, 0);
        _light.LightColor = state.Colour;
        _light.LightEnergy = state.Energy;
        _light.DirectionalShadowMaxDistance = shadowMetres;
        _environment.AmbientLightColor = state.AmbientColour;
        _environment.AmbientLightEnergy = state.AmbientEnergy;

        // The surroundings are unshaded, so they are tinted like level ground.
        var tint = state.OnLevelGround / LightState.Neutral.OnLevelGround;
        var background = Palette.Background.SrgbToLinear();
        _environment.BackgroundColor = new Color(background.R * tint.X, background.G * tint.Y, background.B * tint.Z).LinearToSrgb();
        RenderingServer.GlobalShaderParameterSet(TintParameter, tint);

        LampLight = state.LampLight;
        RenderingServer.GlobalShaderParameterSet(LampLightParameter, LampLight);
    }

    private static float StrengthAt(int speed) =>
        (float)Math.Clamp(Math.Log(SecondsPerDay / speed / HiddenDaySeconds) / Math.Log(FullDaySeconds / HiddenDaySeconds), 0, 1);
}
