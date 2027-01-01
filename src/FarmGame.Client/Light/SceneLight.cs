using FarmGame.Client.Style;
using Godot;

namespace FarmGame.Client.Light;

/// <summary>Lights the map by the time of day. The faster the days go by, the more the light stays as it was before.</summary>
public sealed partial class SceneLight : Node3D
{
    private const double SecondsPerDay = 86_400;

    /// <summary>Days this long on screen show fully.</summary>
    private const double FullDaySeconds = 120;

    /// <summary>Days this short on screen don't show at all.</summary>
    private const double HiddenDaySeconds = 8;

    /// <summary>How long it takes to fade between the held light, the time of day and plain daylight.</summary>
    private const float FadeSeconds = 1;

    private static readonly StringName TintParameter = "light_tint";
    private static readonly StringName LampLightParameter = "lamp_light";

    private readonly DirectionalLight3D _light = new()
    {
        ShadowEnabled = true,
        ShadowOpacity = 0.75f,
        DirectionalShadowMode = DirectionalLight3D.ShadowMode.Parallel2Splits,
        DirectionalShadowSplit1 = 0.4f,
        DirectionalShadowBlendSplits = true,
    };

    private readonly Godot.Environment _environment = new()
    {
        BackgroundMode = Godot.Environment.BGMode.Color,
        AmbientLightSource = Godot.Environment.AmbientSource.Color,
    };

    /// <summary>How much of the time of day shows, from 0 to 1. Null before the first frame.</summary>
    private float? _strength;

    /// <summary>The last time that showed fully. Its light is held while the days go by too fast.</summary>
    private DateTime _held;

    /// <summary>How much of plain daylight shows, from 0 to 1. Null before the first frame.</summary>
    private float? _neutral;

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
        if (_strength is null) _held = time;
        var strength = Fade(ref _strength, StrengthAt(speed), delta);
        var neutral = Fade(ref _neutral, isNeutral ? 1 : 0, delta);
        if (strength >= 1) _held = time;
        var state = Daylight.At(_held).Lerp(Daylight.At(time), strength).Lerp(LightState.Neutral, neutral);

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

    private static float Fade(ref float? share, float wanted, double delta)
    {
        var now = Mathf.MoveToward(share ?? wanted, wanted, (float)delta / FadeSeconds);
        share = now;
        return now;
    }

    private static float StrengthAt(int speed) =>
        (float)Math.Clamp(Math.Log(SecondsPerDay / speed / HiddenDaySeconds) / Math.Log(FullDaySeconds / HiddenDaySeconds), 0, 1);
}
