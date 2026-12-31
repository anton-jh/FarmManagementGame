using Godot;

namespace FarmGame.Client.Light;

/// <summary>The light on the whole map: one light from the sky, and the light that comes from everywhere.</summary>
/// <param name="HeightDegrees">How high the light stands above the horizon.</param>
/// <param name="YawDegrees">0 shines away from the camera, positive to the left.</param>
/// <param name="LampLight">How strongly lamps show, from 0 to 1.</param>
public readonly record struct LightState(float HeightDegrees, float YawDegrees, Color Colour, float Energy, Color AmbientColour, float AmbientEnergy, float LampLight)
{
    /// <summary>Plain daylight, for overlays and for speeds at which the days go by too fast.</summary>
    public static LightState Neutral { get; } = new(48, -35, new Color("fff0d6"), 1.1f, new Color("d5e2ee"), 0.38f, 0);

    /// <summary>What level ground receives, in linear colour.</summary>
    public Vector3 OnLevelGround => Linear(Colour) * Energy * Mathf.Sin(Mathf.DegToRad(HeightDegrees)) + Linear(AmbientColour) * AmbientEnergy;

    public LightState Lerp(LightState to, float share) => new(
        Mathf.Lerp(HeightDegrees, to.HeightDegrees, share),
        Mathf.Lerp(YawDegrees, to.YawDegrees, share),
        Colour.Lerp(to.Colour, share),
        Mathf.Lerp(Energy, to.Energy, share),
        AmbientColour.Lerp(to.AmbientColour, share),
        Mathf.Lerp(AmbientEnergy, to.AmbientEnergy, share),
        Mathf.Lerp(LampLight, to.LampLight, share));

    private static Vector3 Linear(Color colour)
    {
        var linear = colour.SrgbToLinear();
        return new Vector3(linear.R, linear.G, linear.B);
    }
}
