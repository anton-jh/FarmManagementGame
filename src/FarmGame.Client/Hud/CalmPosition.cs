using Godot;

namespace FarmGame.Client.Hud;

/// <summary>
/// Follows something that moves over the map, averaged over a short time, so that what jumps to and fro between frames
/// at high game speeds has a place on the screen that the eye can follow. It is on the map, so moving the camera has no part in it.
/// </summary>
public sealed class CalmPosition
{
    private const float ShortestSeconds = 0.3f, LongestSeconds = 1.2f;

    /// <summary>Up to about one simulated minute per second, only the shortest time is needed.</summary>
    private const float SecondsPerRootSpeed = 0.04f;

    private Vector3? _last;

    /// <summary>Averaged once. Averaging it again takes out the small jumps that are left.</summary>
    private Vector3 _once;

    public Vector3 Metres { get; private set; }

    /// <summary>How fast what it follows moves in real time, averaged as well.</summary>
    public float MetresPerSecond { get; private set; }

    /// <summary>The next <see cref="Follow"/> starts right at the place it is given.</summary>
    public void Forget() => _last = null;

    /// <param name="gameSpeed">Simulated seconds per real second. A vehicle crosses a field faster the higher it is, so the average is over longer.</param>
    public void Follow(Vector3 metres, int gameSpeed, float realSeconds)
    {
        if (_last is not { } last)
        {
            (_last, _once, Metres, MetresPerSecond) = (metres, metres, metres, 0);
            return;
        }
        _last = metres;
        if (realSeconds <= 0) return;
        var share = Share(realSeconds, Mathf.Clamp(SecondsPerRootSpeed * Mathf.Sqrt(gameSpeed), ShortestSeconds, LongestSeconds) / 2);
        _once = _once.Lerp(metres, share);
        Metres = Metres.Lerp(_once, share);
        MetresPerSecond = Mathf.Lerp(MetresPerSecond, last.DistanceTo(metres) / realSeconds, Share(realSeconds, ShortestSeconds));
    }

    /// <summary>How much of the way to go in this frame, so that the movement looks the same at any frame rate.</summary>
    public static float Share(float realSeconds, float overSeconds) => 1 - Mathf.Exp(-realSeconds / overSeconds);
}
