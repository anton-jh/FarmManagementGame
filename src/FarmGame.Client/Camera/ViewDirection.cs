using Godot;

namespace FarmGame.Client.Camera;

/// <summary>Which way the camera looks. Never so low that the horizon comes into view, and never straight down.</summary>
/// <param name="yawDegrees">0 looks towards the top of the map, positive to the left.</param>
/// <param name="pitchDegrees">How far down it looks.</param>
public readonly struct ViewDirection(float yawDegrees, float pitchDegrees)
{
    private const float LowestPitchDegrees = 25;
    private const float HighestPitchDegrees = 85;

    public static ViewDirection Start { get; } = new(30, 48);

    public float YawDegrees { get; } = yawDegrees;

    public float PitchDegrees { get; } = Mathf.Clamp(pitchDegrees, LowestPitchDegrees, HighestPitchDegrees);

    public Vector3 Rotation => new(Mathf.DegToRad(-PitchDegrees), Mathf.DegToRad(YawDegrees), 0);

    public ViewDirection Turned(float yawDegrees, float pitchDegrees) => new(YawDegrees + yawDegrees, PitchDegrees + pitchDegrees);

    public ViewDirection Lerp(ViewDirection to, float share) =>
        new(Mathf.Lerp(YawDegrees, to.YawDegrees, share), Mathf.Lerp(PitchDegrees, to.PitchDegrees, share));

    /// <summary>The same direction, with its yaw counted so that turning there from another direction is the shortest way.</summary>
    public ViewDirection NearestTo(ViewDirection from) =>
        new(from.YawDegrees + Mathf.Wrap(YawDegrees - from.YawDegrees, -180, 180), PitchDegrees);
}
