using System.Diagnostics;

namespace FarmGame.Desktop.Hud;

/// <summary>Frames per second, averaged over half-second windows.</summary>
public sealed class FrameRateCounter
{
    private const double WindowSeconds = 0.5;

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private int _framesInWindow;

    public double FramesPerSecond { get; private set; }

    /// <summary>Call once per drawn frame.</summary>
    public void CountFrame()
    {
        _framesInWindow++;
        var elapsedSeconds = _clock.Elapsed.TotalSeconds;
        if (elapsedSeconds < WindowSeconds) return;

        FramesPerSecond = _framesInWindow / elapsedSeconds;
        _framesInWindow = 0;
        _clock.Restart();
    }
}
