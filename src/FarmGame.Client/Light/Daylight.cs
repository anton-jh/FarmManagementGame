using Godot;

namespace FarmGame.Client.Light;

/// <summary>
/// The light at each time of the year. Sunrise and sunset follow the date; the rest is chosen for looks, so that the
/// shadows suit the direction the camera starts in and the nights stay readable. The clock shows solar time: the sun is highest at 12:00.
/// </summary>
public static class Daylight
{
    /// <summary>Lund, like the climate (08, §1).</summary>
    private const float LatitudeDegrees = 55.7f;

    private const float AxialTiltDegrees = 23.44f;

    /// <summary>How far to each side the light swings. Seen from the starting direction, it never comes from behind the map.</summary>
    private const float WidestYawDegrees = 60;

    private const float LowestLightDegrees = 16;
    private const float HighestLightDegrees = 52;

    /// <summary>From night to day, by the sun's height. A negative height is below the horizon.</summary>
    private static readonly Stage[] Stages =
    [
        new(-8, new Color("c8d6f6"), 0.32f, new Color("b2c3de"), 0.45f, 1),
        new(-3, new Color("d9b3b8"), 0.2f, new Color("aeaccb"), 0.52f, 1),
        new(2, new Color("ffb27c"), 0.36f, new Color("bfb4c4"), 0.46f, 0.5f),
        new(8, new Color("ffd9a8"), 0.65f, new Color("cdd3de"), 0.4f, 0),
        new(14, new Color("fff0d6"), 0.82f, new Color("d5e2ee"), 0.38f, 0),
    ];

    public static LightState At(DateTime time)
    {
        var hourAngle = (float)(time.TimeOfDay.TotalDays - 0.5) * Mathf.Tau;
        var sun = SunHeightDegrees(time.DayOfYear, hourAngle);
        var stage = StageAt(sun);
        // At night the same light is the moon. It swings back, so that it never jumps.
        var height = Math.Min(LowestLightDegrees + 1.2f * Math.Abs(sun), HighestLightDegrees);
        return new LightState(height, -WidestYawDegrees * Mathf.Sin(hourAngle), stage.Colour, stage.OnGround / Mathf.Sin(Mathf.DegToRad(height)), stage.AmbientColour, stage.AmbientEnergy, stage.LampLight);
    }

    private static float SunHeightDegrees(int dayOfYear, float hourAngle)
    {
        var declination = -Mathf.DegToRad(AxialTiltDegrees) * Mathf.Cos(Mathf.Tau * (dayOfYear + 10) / 365);
        var latitude = Mathf.DegToRad(LatitudeDegrees);
        return Mathf.RadToDeg(Mathf.Asin(Mathf.Sin(latitude) * Mathf.Sin(declination) + Mathf.Cos(latitude) * Mathf.Cos(declination) * Mathf.Cos(hourAngle)));
    }

    private static Stage StageAt(float sunDegrees)
    {
        if (sunDegrees <= Stages[0].SunDegrees) return Stages[0];
        for (var i = 1; i < Stages.Length; i++)
        {
            if (sunDegrees < Stages[i].SunDegrees) return Stages[i - 1].Lerp(Stages[i], Mathf.InverseLerp(Stages[i - 1].SunDegrees, Stages[i].SunDegrees, sunDegrees));
        }
        return Stages[^1];
    }

    /// <param name="OnGround">What level ground receives from the sun or moon, so that a low light isn't a dark one.</param>
    private readonly record struct Stage(float SunDegrees, Color Colour, float OnGround, Color AmbientColour, float AmbientEnergy, float LampLight)
    {
        public Stage Lerp(Stage to, float share) => new(
            Mathf.Lerp(SunDegrees, to.SunDegrees, share),
            Colour.Lerp(to.Colour, share),
            Mathf.Lerp(OnGround, to.OnGround, share),
            AmbientColour.Lerp(to.AmbientColour, share),
            Mathf.Lerp(AmbientEnergy, to.AmbientEnergy, share),
            Mathf.Lerp(LampLight, to.LampLight, share));
    }
}
